# C# 核心基础与 ASP.NET Core 机制（阶段 33 补漏）

> 2026-11-25 主线：C# 五节快速复习（值/引用、OOP、委托事件、LINQ、GC）+ ASP.NET Core 核心机制（Kestrel、Model Binding、路由约束、API Versioning、请求生命周期）。
> 实验代码：`src/ConsoleApp1/Program.cs`（值/引用类型实验）
> 配套：[网关与服务发现](15-网关与服务发现.md) · [高并发设计](16-高并发订单系统设计.md) · [面试准备](06-高级岗位与面试准备.md)

---

## 一、C# 核心基础（面试缺口补漏）

### 1. 值类型 vs 引用类型与装箱

```csharp
int a = 10; int b = a; b = 20;      // a 仍是 10（复制数据）
var user1 = new User { Name = "张三" };
var user2 = user1; user2.Name = "李四";  // user1.Name 也变 "李四"（复制引用）
```

- **装箱**：值类型转 `object` 产生堆分配（拆箱反向）；`List<int>` 泛型免装箱，`ArrayList` 每次装箱
- **坑**：类的 `struct` 属性是**副本** —— `user.Point.X = 99` 改的是副本（若 User 实例共享则互相影响）

### 2. OOP 三组高频辨析

| 题目 | 要点 |
| --- | --- |
| abstract class vs interface | 抽象类有**字段/构造函数**（单继承）；接口是能力契约（多实现） |
| `override` vs `new` | `override` 参与虚方法链、`A obj = new C()` 调 C 的实现；`new` 只隐藏，`A obj = new C()` 调 A 的实现 |
| 封装 | 属性 `private set` + 领域方法控制状态（DDD 聚合守卫即此） |

### 3. 委托与事件

- `Action<T>` 无返回 / `Func<..., TResult>` 有返回 / `Predicate<T>` 返回 bool
- `event` 限制外部只能 `+=/-=`，不能直接触发
- ⚠️ **C# event ≠ 领域事件**：领域事件（`OrderPaidEvent` + Outbox）是业务概念，跨进程靠集成事件（MQ）

### 4. IEnumerable vs IQueryable（高频）

| | `IEnumerable<T>` | `IQueryable<T>` |
| --- | --- | --- |
| 执行 | 内存 LINQ，立即对集合操作 | **表达式树 + 查询提供程序** |
| `Where` | 立即执行委托 | **只构建表达式**，`ToListAsync()` 才转 SQL |
| 典型场景 | `List<T>` 内存过滤 | EF Core 下推数据库 |

- **延迟执行**：两者都延迟，`ToList()` 终结；EF 必须用 `IQueryable` 才能生成 SQL（`AsEnumerable()` 后再 Where = 把全表拉进内存）

### 5. IDisposable 与 GC

- **DI 管理的 Scoped `DbContext` 不要手动 Dispose**（容器统一释放）；自己 `new` 的才 `using`
- GC 分代：Gen 0/1/2，**LOH ≥ 约 85KB** 直接进大对象堆；观测用 `dotnet-counters`（allocation-rate/gc-heap-size）
- `IDisposable` 模板：`Dispose(bool disposing)` + `GC.SuppressFinalize(this)`（终结器只管非托管）

## 二、ASP.NET Core 核心机制

### 6. Kestrel 与反向代理

- **Kestrel** = .NET 内置 Web 服务器；生产前置 **Nginx/ALB** 做反向代理、HTTPS 终止、负载均衡
- IIS 进程内（`w3wp.exe`）/ 进程外两种托管模式

### 7. Model Binding 与 Validation

**`[ApiController]` 参数绑定推断**（不用标注特性时）：

| 参数类型 | 默认绑定 |
| --- | --- |
| 名称匹配路由模板 | Route |
| 简单类型（int/string...） | **Query** |
| 复杂类型（自定义类） | **Body** |
| `IFormFile` | Form |
| DI 已注册类型 | `[FromServices]` |

- ⚠️ **无 `[ApiController]` 时复杂类型不会自动读 JSON Body**；一个 Action 只能有一个 `[FromBody]`
- 验证失败自动 400 `ValidationProblemDetails`（无需手写 `ModelState.IsValid`）；验证分三层：DTO DataAnnotations/FluentValidation → Application → Domain

### 8. 路由约束与模板

```csharp
[HttpGet("{id:int:min(1)}")]      // int/long/guid/bool/decimal/alpha/min(n)/range(a,b)/length(n)
[HttpGet("{id?}")]                // 可选参数
[HttpGet("{id:int=1}")]           // 默认值
[HttpGet("files/{*filePath}")]    // catch-all 通配
```

- **约束不匹配 → 404**（不是 400）；绑定到值后验证失败 → 400

### 9. API Versioning（`Asp.Versioning.Mvc`）

```csharp
builder.Services.AddApiVersioning(o => {
    o.DefaultApiVersion = new ApiVersion(1, 0);
    o.AssumeDefaultVersionWhenUnspecified = true;
    o.ReportApiVersions = true;
}).AddMvc();
// [ApiVersion(1.0)] [Route("api/v{version:apiVersion}/orders")]
```

- 三种传递方式：URL 路径 / Query `?api-version=1.0` / Header
- **破坏性变更才升版**（判断标准是兼容性）；多版本生成 `/swagger/v1/swagger.json`、`/v2/`
- OpenAPI 是规范、Swagger UI 是展示工具（关系别答反）

### 10. 请求生命周期（完整链）

```
Kestrel → Middleware 洋葱 → Routing → Authentication → Authorization
        → Model Binding → Validation → Action(Filter) → Result
```
- `UseAuthentication()` 必须先于 `UseAuthorization()`

## 三、面试速记卡

- 「值/引用类型区别？」→ 栈复制 vs 堆引用；装箱开销；struct 属性是副本
- 「override 和 new？」→ 虚分发 vs 隐藏；`A obj = new C()` 输出看哪个
- 「IEnumerable vs IQueryable？」→ 内存委托 vs 表达式树下推 SQL；`AsEnumerable()` 后 Where 是陷阱
- 「没标特性的参数怎么绑定？」→ 路由名→Route、简单→Query、复杂→Body；约束不匹配 404
- 「什么时候升 API 版本？」→ 破坏性变更；`Asp.Versioning.Mvc`
- 「Kestrel 和 Nginx 分工？」→ Kestrel 处理请求，Nginx 反代/终止 HTTPS/负载均衡
