
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;
using OrderManagement.Api.DTOs.AI;

namespace OrderManagement.Api.Services.AI;

public class AIChatService
{
    private readonly IChatClient _chatClient;
    private readonly InMemoryConversationStore _store;
    private readonly ILogger<AIChatService> _logger;
    
    private readonly OrderTools _orderTools;

    private const string SystemPrompt = """
                                        你是一名资深的 .NET 后端架构师和技术专家。

                                        请遵循以下规则：
                                        1. 始终使用简体中文回答。
                                        2. 优先使用 ASP.NET Core 和 C# 技术栈举例。
                                        3. 回答要准确、专业，符合企业级项目实践。
                                        4. 解释技术概念时，尽量结合代码示例。
                                        5. 如果问题涉及代码，请给出完整、可理解的示例。
                                        6. 不确定的内容要明确说明，不要编造。
                                        
                                        当用户要求取消订单时：
                                        1. 调用 RequestCancelOrderAsync 创建取消申请。
                                        2. 不得直接声称订单已经取消。
                                        3. 必须将工具返回的 operationId 原样展示给用户。
                                        4. 明确告诉用户需要确认申请后才会真正取消订单。
                                        5. 如果工具调用失败，必须如实告知用户。
                                        """;

    public AIChatService(
        IChatClient chatClient,
        InMemoryConversationStore store,
        ILogger<AIChatService> logger,
        OrderTools orderTools)
    {
        _store = store;
        _logger = logger;
        _orderTools = orderTools;
        _chatClient = new ChatClientBuilder(chatClient)
            .UseFunctionInvocation()
            .Build();
    }

    public async Task<AIChatResponse> ChatAsync(
        Guid? conversationId,
        string question,
        CancellationToken cancellationToken = default)
    {
        // 没有会话 ID，就创建一个新的会话
        var currentConversationId =
            conversationId ?? Guid.NewGuid();

        // 获取会话历史
        var conversation =
            _store.GetOrCreate(currentConversationId);


        // 同一个会话串行处理
        await conversation.Lock.WaitAsync(cancellationToken);

        try
        {
            // 清空本次请求之前的申请 ID
            _orderTools.LastPendingOperationId = null;

            // 第一次对话时，初始化 System Prompt
            if (conversation.Messages.Count == 0)
            {
                conversation.Messages.Add(
                    new ChatMessage(ChatRole.System, SystemPrompt));
            }

            // 保存用户消息
            conversation.Messages.Add(
                new ChatMessage(ChatRole.User, question));
            var options = new ChatOptions
            {
                Temperature = 0.3f,
                MaxOutputTokens = 1000,
                
                Tools = 
                [
                    AIFunctionFactory.Create(_orderTools.GetOrderStatusAsync),
                    AIFunctionFactory.Create(_orderTools.GetMyOrderCountAsync),
                    AIFunctionFactory.Create(_orderTools.GetOrderDetailAsync),
                    AIFunctionFactory.Create(_orderTools.RequestCancelOrderAsync),
                ]
            };
            //

            var stopwatch = Stopwatch.StartNew();

            using var timeoutCts =
                CancellationTokenSource.CreateLinkedTokenSource(
                    cancellationToken);

// 最多等待 60 秒
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(60));

            try
            {
                var response = await _chatClient.GetResponseAsync(
                    conversation.Messages,
                    options,
                    timeoutCts.Token);

                stopwatch.Stop();

                var answer = response.Text ?? string.Empty;

                conversation.Messages.AddRange(response.Messages);

                // 记录本次 AI 调用耗时和 Token 使用量
                _logger.LogInformation(
                    "AI 调用成功。ConversationId={ConversationId}, " +
                    "DurationMs={DurationMs}, InputTokens={InputTokens}, " +
                    "OutputTokens={OutputTokens}, TotalTokens={TotalTokens}",
                    currentConversationId,
                    stopwatch.ElapsedMilliseconds,
                    response.Usage?.InputTokenCount,
                    response.Usage?.OutputTokenCount,
                    response.Usage?.TotalTokenCount);

                while (conversation.Messages.Count > 21)
                {
                    //conversation.Messages.RemoveRange(1, 2);
                }

                return new AIChatResponse
                {
                    ConversationId = currentConversationId,
                    Answer = answer,
                    PendingOperationId = _orderTools.LastPendingOperationId,
                };
            }
            catch (OperationCanceledException ex)
                when (!cancellationToken.IsCancellationRequested)
            {
                // 这是服务端设置的 60 秒超时，而不是客户端主动取消
                stopwatch.Stop();

                conversation.Messages.RemoveAt(
                    conversation.Messages.Count - 1);

                _logger.LogWarning(
                    ex,
                    "AI 调用超时。ConversationId={ConversationId}, DurationMs={DurationMs}",
                    currentConversationId,
                    stopwatch.ElapsedMilliseconds);

                throw new TimeoutException("AI 服务响应超时，请稍后重试。", ex);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                // 客户端断开连接或主动取消请求
                stopwatch.Stop();

                conversation.Messages.RemoveAt(
                    conversation.Messages.Count - 1);

                _logger.LogInformation(
                    "AI 请求被客户端取消。ConversationId={ConversationId}",
                    currentConversationId);

                throw;
            }
            catch (Exception ex)
            {
                stopwatch.Stop();

                conversation.Messages.RemoveAt(
                    conversation.Messages.Count - 1);

                _logger.LogError(
                    ex,
                    "AI 调用失败。ConversationId={ConversationId}, DurationMs={DurationMs}",
                    currentConversationId,
                    stopwatch.ElapsedMilliseconds);

                throw;
            }

        }
        finally
        {
            conversation.Lock.Release();
        }
    }


    // 新增：流式调用
    public async IAsyncEnumerable<string> ChatStreamAsync(
        string question,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var messages = new[]
        {
            new ChatMessage(ChatRole.User, question)
        };

        await foreach (var update in _chatClient.GetStreamingResponseAsync(
                           messages,
                           cancellationToken: cancellationToken))
        {
            if (!string.IsNullOrEmpty(update.Text))
            {
                yield return update.Text;
            }
        }
    }
}