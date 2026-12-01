# .NET AI 实战：Microsoft.Extensions.AI + MiMo 接入（阶段 37，对话 30~32 归拢）

> 2026-11-27：.NET AI 阶段 —— 技术栈区分 → `IChatClient` 统一抽象接入 MiMo → 强类型配置 → SSE 流式 → System Prompt → 多轮对话记忆 → ChatOptions 生成控制。
> 实验代码：`Services/AI/`（AIChatService/ConversationState/InMemoryConversationStore）、`Controllers/AIController.cs`、`Settings/AISettings.cs`
> 配套：[ABP 框架](17-ABP框架学习.md) · [路线图](03-问题清单与学习路线图.md) · [面试准备](06-高级岗位与面试准备.md)

---

## 一、.NET AI 技术栈地图（先分清再学）

| 技术 | 用途 |
| --- | --- |
| **Microsoft.Extensions.AI** | **统一抽象层**：`IChatClient` / `IEmbeddingGenerator<TInput,TEmbedding>` / `IImageGenerator`，换模型只改 DI |
| Microsoft.Extensions.VectorData | 向量存储抽象（RAG 用） |
| AI.Evaluation | 评估 |
| Microsoft Agent Framework | Agent 编排（下一阶段） |
| Semantic Kernel | 老牌编排框架 → 降为「了解」 |

- 版本结论：**`Microsoft.Extensions.AI 11.0.1` 支持 net10.0，无需升级 .NET 10**
- 路线（六阶段）：①综合面试 ②ABP ③**AI 基础（当前位置）** ④RAG ⑤Agent Framework + MCP ⑥Order AI Assistant 项目

## 二、接入：IChatClient 注册

```bash
dotnet add package Microsoft.Extensions.AI.OpenAI --version 11.0.1
dotnet user-secrets set "AI:ApiKey" "..."     # 配置键：AI:ApiKey / AI:BaseUrl / AI:Model
```

```csharp
// 强类型配置（AISettings.SectionName = "AI"）
builder.Services.AddOptions<AISettings>()
    .Bind(builder.Configuration.GetSection(AISettings.SectionName))
    .Validate(x => Uri.TryCreate(x.BaseUrl, UriKind.Absolute, out _), "AI:BaseUrl must be a valid URL")
    .ValidateOnStart();                        // 启动即校验（当前测试失败根因，见问题清单）

// Singleton：SDK 线程安全 + 复用 HTTP 连接
builder.Services.AddSingleton<IChatClient>(_ => new OpenAI.Chat.ChatClient(
    model: aiSettings.Model,
    credential: new System.ClientModel.ApiKeyCredential(aiSettings.ApiKey),
    options: new OpenAIClientOptions { Endpoint = new Uri(aiSettings.BaseUrl) }
).AsIChatClient());

builder.Services.AddSingleton<InMemoryConversationStore>();   // 跨请求共享历史
builder.Services.AddTransient<AIChatService>();
```

- **生命周期**：`IChatClient` Singleton / `InMemoryConversationStore` Singleton / `AIChatService` Transient
- MiMo 两种 BaseUrl：按量付费 `https://api.xiaomimimo.com/v1`（sk-）/ Token Plan `https://token-plan-cn.xiaomimimo.com/v1`（tp-）—— **Token Plan 官方禁止自建后端，须换按量付费 Key**

### ⚠️ .env 加载时序陷阱（排错实录）

```csharp
DotNetEnv.Env.Load(Path.Combine(builder.Environment.ContentRootPath, ".env"));
builder.Configuration.AddEnvironmentVariables();   // 必须再加一次！CreateBuilder 已构建配置源
```
- `AI__ApiKey` 双下划线映射 `:`；配置键不区分大小写；`.env` 要进 `.gitignore`

## 三、非流式对话接口

```csharp
[HttpPost("chat")]
public async Task<ActionResult<AIChatResponse>> ChatAsync([FromBody] AIChatRequest request, CancellationToken ct)
{
    if (string.IsNullOrWhiteSpace(request.Question)) return BadRequest("Question 不能为空");
    var result = await _chatService.ChatAsync(request.ConversationId, request.Question, ct);
    return Ok(result);
}
```

- 调用链：`_chatClient.GetResponseAsync(conversation.Messages, ct)` → `response.Text`
- **慢的根因**：非流式要等完整生成（首字节延迟大）→ 解法就是流式

## 四、SSE 流式接口 ⭐

```csharp
// Service 侧：IAsyncEnumerable
public async IAsyncEnumerable<string> ChatStreamAsync(string question,
    [EnumeratorCancellation] CancellationToken ct = default)
{
    await foreach (var update in _chatClient.GetStreamingResponseAsync(
        [new ChatMessage(ChatRole.User, question)], ct))
        if (!string.IsNullOrEmpty(update.Text)) yield return update.Text;
}

// Controller 侧：SSE 协议
Response.ContentType = "text/event-stream";
Response.Headers.CacheControl = "no-cache";
await foreach (var chunk in _chatService.ChatStreamAsync(request.Question, ct))
{
    var data = chunk.Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\ndata: ");
    await Response.WriteAsync($"data: {data}\n\n", ct);   // data: 前缀 + 空行分隔
    await Response.Body.FlushAsync(ct);                    // 立即冲刷，否则全在缓冲里
}
```

- **中文乱码根因**：`JsonSerializer.Serialize` 默认转义非 ASCII（`\u4F9D...`）→ **直接输出 UTF-8 文本**，别序列化
- SSE 格式：`data: <内容>\n\n`；换行要转成 `data: ` 前缀；测试用 `curl -N` 关闭缓冲

## 五、System Prompt 与多轮对话记忆

```csharp
private const string SystemPrompt = """
    你是一名资深的 .NET 后端架构师和技术专家。请遵循以下规则：
    1. 始终使用简体中文回答。 2. 优先使用 ASP.NET Core 和 C# 技术栈举例。...
    """;
```

- **模型不记忆 HTTP 请求** —— 后端必须存历史并**整体重发**（`List<ChatMessage>` 含 System/User/Assistant）
- **Assistant 消息也要存**，否则模型不知道自己说过什么
- **并发**：`ConcurrentDictionary<Guid, ConversationState>` + **`SemaphoreSlim(1,1)` 串行化同会话**；`finally Lock.Release()`
- **滑动窗口**：保留 System + 最近 10 轮（`while (Count > 21) RemoveRange(1, 2)`）—— 上下文有限，历史过长 = Token 费用/延迟上升（截断/摘要/压缩是进阶）
- **失败回滚**：catch 中 `RemoveAt(Count-1)` 移除未完成的用户消息再 throw
- ⚠️ **上下文记忆 ≠ 长期记忆**；生产要用户隔离、过期、持久化（Redis/PostgreSQL）
- ⚠️ 当前流式接口**未接会话历史**（单条 User 消息、无 System/无锁）—— 见问题清单

## 六、ChatOptions 生成控制

```csharp
var options = new ChatOptions { Temperature = 0.3f, MaxOutputTokens = 1000 };
var response = await _chatClient.GetResponseAsync(conversation.Messages, options, ct);
```

| 参数 | 作用 | 取值建议 |
| --- | --- | --- |
| **Temperature** | 随机性 | 0.0 稳定 / **0.3 技术问答** / 0.7~1.0 多样；≠ 准确率 |
| **MaxOutputTokens** | 限制**输出** Token（非字符） | 防冗长控成本；只限输出，输入历史也耗 Token |
| **TopP** | 核采样（累计概率阈值 0.9） | **别与 Temperature 同时随意调** |

- 职责分工：**ChatMessage 发什么、System Prompt 定规则、ChatOptions 控怎么生成**
- 参数应**配置化**（`"AI": { "Temperature": 0.3 }` + Options 绑定分环境），不写死

## 七、下一节预告

**AI 调用的可靠性与可观测性**：超时、重试、日志、异常、**Token 用量与成本控制**。

## 八、面试速记卡

- 「换大模型要改代码吗？」→ 不要，`IChatClient` 统一抽象，DI 注册换实现
- 「流式为什么快？」→ 首字节即返回（SSE），非流式等完整生成；SSE 格式 `data: x\n\n` + Flush
- 「多轮对话怎么实现？」→ 后端存 `List<ChatMessage>` 整体重发 + 滑窗裁剪 + 同会话 SemaphoreSlim 串行
- 「上下文越长越？」→ Token 费用/延迟上升，需截断/摘要/压缩
- 「Temperature 调高会更准吗？」→ 不会，只影响多样性；准确靠 Prompt/检索/评估
- 「AI 配置放哪？」→ 强类型 AISettings + ValidateOnStart；敏感 Key 走 user-secrets/环境变量，不进 Git
