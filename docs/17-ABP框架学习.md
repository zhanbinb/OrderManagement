# ABP Framework 框架学习（阶段 36，对话 27~30 归拢）

> 2026-11-26~27：ABP 全套主线 —— CLI 安装排错 → 项目生成 → Module/ApplicationService/Repository → UoW/DTO/DI/权限/多租户/EventBus/审计/BackgroundJobs → Auto API/Caching/Settings 总结。
> 产出项目：`abp-learning/OrderManagement.Abp`（12 项目编译通过）
> 配套：[高并发设计](16-高并发订单系统设计.md) · [.NET AI 实战](18-dotnet-ai实战.md) · [路线图](03-问题清单与学习路线图.md)

---

## 一、ABP 是什么 & 分层

**构建在 ASP.NET Core 之上的企业级框架**：开箱即给 ApplicationService / Repository / UnitOfWork / 权限 / 多租户 / EventBus / 审计。

```
HttpApi.Host   ← Program.cs、Kestrel、中间件（可运行）
HttpApi        ← 类库，HTTP 适配（Controller/Razor）
Application    ← 应用服务 + DTO（用例编排）
Domain.Shared  ← 无依赖的常量/枚举/异常
Domain         ← 聚合根/领域服务/仓储接口
EntityFrameworkCore ← EF 实现 + DbContext
```

- **两种 API 暴露方式**：① Application 直接对外（Auto API Controllers 按约定生成）② HttpApi 写 Controller 调 Application（需要自定义 HTTP 语义时）

## 二、CLI 与项目生成（排错实录）

| 坑 | 解法 |
| --- | --- |
| `Volo.Abp.Cli` / `Volo.Abp.Studio.Cli` 报 `DotnetToolSettings.xml` 缺失 | NuGet 缓存坏：`rm -rf ~/.nuget/packages/volo.abp.studio.extensions.standardsolutiontemplates` + `dotnet nuget locals all --clear` |
| 官方推荐哪个 CLI？ | **`Volo.Abp.Studio.Cli`**（新版，版本序列独立 3.x；`Volo.Abp.Cli` 是 legacy `--old` 10.x —— 版本号大 ≠ 新） |
| `abp new` 日志卡在 `StandardSolutionTemplates` | 假死，文件可能已生成（在 `abp-learning/` 根下） |
| **CS0146 循环基类** | `AbpPageModel : AbpPageModel` 同名遮蔽 → 全限定名 `Volo.Abp.AspNetCore.Mvc.UI.RazorPages.AbpPageModel` |

```bash
dotnet new globaljson --sdk-version 10.0.403          # 固定 SDK
dotnet tool install -g Volo.Abp.Studio.Cli --version 3.1.6 --no-cache
abp new OrderManagement.Abp --template app
dotnet build OrderManagement.Abp.slnx                  # 12 项目成功
```

## 三、Module 模块机制

```csharp
[DependsOn(typeof(AbpAutofacModule), typeof(AbpAspNetCoreMvcModule))]
public class OrderManagementAbpModule : AbpModule {
    public override void ConfigureServices(ServiceConfigurationContext context) { /* DI 注册 */ }
    public override void OnApplicationInitialization(ApplicationInitializationContext ctx) { /* 中间件管道 */ }
}
```

- `[DependsOn]` 声明依赖 → 框架**拓扑排序**加载；还有 PreConfigure / OnPreApplicationInitialization 等扩展点
- **模块化单体的基础**：业务模块间只通过公开接口/领域事件交互

## 四、ApplicationService 与自动 API

```csharp
public class OrderAppService : ApplicationService {
    private readonly IRepository<Order, Guid> _orderRepository;
    public async Task<OrderDto> GetAsync(Guid id) =>
        ObjectMapper.Map<Order, OrderDto>(await _orderRepository.GetAsync(id));
}
```

- **按约定自动生成 API**：`Configure<AbpAspNetCoreMvcOptions>(o => o.ConventionalControllers.Create(typeof(XxxModule).Assembly))` → `GetAsync` → `GET /api/app/order/{id}`
- 基类自带：`ObjectMapper`、`CurrentUser`、`CurrentTenant`、`L`（本地化）、`Logger`、`GuidGenerator`
- **必须返回 DTO 而非 Entity**；`[RemoteService(IsEnabled = false)]` 可禁止暴露

## 五、Repository 仓储

```csharp
// 通用仓储：GetAsync/FindAsync/InsertAsync/UpdateAsync/DeleteAsync/GetListAsync/GetQueryableAsync
// GetQueryableAsync() 不执行 SQL，配 AsyncExecuter.ToListAsync 才执行

// 自定义仓储：复杂查询
public class OrderRepository
    : EfCoreRepository<OrderManagementAbpDbContext, Order, Guid>, IOrderRepository {
    public async Task<List<Order>> GetPendingOrdersAsync() =>
        (await GetDbSetAsync()).Where(x => x.Status == OrderStatus.Pending).ToListAsync();
}
```

- **只为聚合根建仓储** —— `OrderItem` 经 `Order` 操作，不建 `OrderItemRepository`（DDD 边界）

## 六、UnitOfWork 工作单元 ⭐

- **比 `BeginTransaction` 高一层**：管理事务 + DbContext + SaveChanges
- `ApplicationService` 方法**自动 UoW**：正常完成提交、异常回滚；**GET 默认无事务、写请求默认有事务**
- `SaveChangesAsync()`（EF 保存）vs `CompleteAsync()`（ABP 完成 UoW，未调用不提交）
- 手动：`_unitOfWorkManager.Begin(requiresNew: true, isTransactional: true)` + `using`
- **UoW ≠ 分布式事务**；外部 HTTP 不得放进长事务
- 💡 **UoW 可脱离 ABP 用于传统 DDD** —— EF Core 的 `DbContext` 本身就是内置 UoW

## 七、DTO / ObjectMapper / DI 自动注册

- DTO 作用：**防暴露**（`CustomerPhone`/`InternalRemark` 不出接口）+ **防耦合**（实体改不影响 API 契约）
- 分页契约：`PagedAndSortedResultRequestDto` / `PagedResultDto<T>`（TotalCount + Items）
- AutoMapper：`Configure<AbpAutoMapperOptions>(o => o.AddMaps<...Module>())`
- DI 自动注册：`ApplicationService`/`DomainService` 按约定注册；标记接口 `ITransientDependency`/`IScopedDependency`/`ISingletonDependency`；**禁止 DbContext 进 Singleton**

## 八、权限 Authorization

```csharp
// 1. 常量树
public class OrderManagementPermissions {
    public const string GroupName = "OrderManagement";
    public static class Orders { public const string Create = GroupName + ".Orders.Create"; }
}
// 2. 定义
public class OrderPermissionDefinitionProvider : PermissionDefinitionProvider {
    public override void Define(IPermissionDefinitionContext context) {
        var group = context.AddGroup(OrderManagementPermissions.GroupName, "Order Management");
        var orders = group.AddPermission(Orders.Default, "Order Management");
        orders.AddChild(Orders.Create, "Create"); }
}
// 3. 使用（无权限 403）
[Authorize(OrderManagementPermissions.Orders.Create)]
```

- 三概念：**Role**（角色）vs **Permission**（权限点）vs **Permission Grant**（授予记录）

## 九、Multi-Tenancy 多租户

| 隔离方案 | 说明 |
| --- | --- |
| 共享表 + TenantId | 默认，省资源 |
| 独立 Schema | 中等隔离 |
| 独立库 | 强隔离（合规） |

- 实体实现 `IMultiTenant { Guid? TenantId }` → 查询**自动过滤**；`ICurrentTenant.Id`（null = Host）
- `_currentTenant.Change(tenantId)` 临时切换上下文 —— **切换 ≠ 授权**（还要权限校验）

## 十、EventBus 与 Outbox/Inbox

```csharp
ILocalEventBus        // 进程内
IDistributedEventBus  // 分布式；未配 MQ 时默认 LocalDistributedEventBus 不跨服务器！
// Eto（事件传输对象）区别于 DTO；订阅：IDistributedEventHandler<T>
```

**`PublishAsync` 发到哪了？有没有持久化？**（对话关键追问）
- 两条路径：① 直接发到 RabbitMQ Exchange ② **存 Outbox 表（与业务同事务）→ 后台 Dispatcher 异步投递**
- 都**不保证恰好一次** → 消费端 **Inbox + 幂等**（与 [08 篇](08-消息队列与幂等-阶段28.md) 同一结论）
- RabbitMQ 持久化三件套：Durable Exchange + Persistent Message + Durable Queue

```csharp
// Outbox 三步
public class XxxDbContext : AbpDbContext<XxxDbContext>, IHasEventOutbox {
    protected override void OnModelCreating(ModelBuilder b) { base.OnModelCreating(b); b.ConfigureEventOutbox(); } }
Configure<AbpDistributedEventBusOptions>(o => o.Outboxes.Configure(c => c.UseDbContext<XxxDbContext>()));
// dotnet ef migrations add AddedEventOutbox
```

## 十一、审计 / 软删除 / 数据过滤

- `FullAuditedAggregateRoot<Guid>` 自带 CreationTime/CreatorId/LastModification*/IsDeleted/DeleterId/DeletionTime
- `ISoftDelete` → 查询**自动过滤** `IsDeleted=false`；临时看全量：`_dataFilter.Disable()`（`IDataFilter<ISoftDelete>`）
- TenantId 过滤同机制

## 十二、Background Jobs

```csharp
public class SendOrderEmailJob : AsyncBackgroundJob<SendOrderEmailArgs>, ITransientDependency {
    public override async Task ExecuteAsync(SendOrderEmailArgs args) => await _emailSender.SendAsync(...);
}
await _backgroundJobManager.EnqueueAsync(args, delay: TimeSpan.FromMinutes(5));   // 30 分钟未支付取消场景
```

- **默认实现不持久化** → 关键任务用 Hangfire（持久化/重试）或 Quartz（Cron）
- 与 EventBus 区别：主动任务 vs 发布订阅；30 分钟超时取消要**重查状态 + 条件更新**防并发

## 十三、Caching 与 Settings（收尾两节）

- **ABP Caching**：`IDistributedCache<T>.GetOrAddAsync`，Cache Aside（更新后删缓存）
- **ABP Settings** vs Options：Settings 是**动态业务配置**（`SettingDefinitionProvider` 定义、`ISettingProvider.GetAsync` 读、范围 Default/Global/Tenant/User）；Options 是**技术配置**（启动绑定）

## 十四、面试速记卡

- 「ABP 分层与普通三层区别？」→ 多 Domain.Shared/HttpApi 拆分 + Module 依赖排序 + 约定优于配置
- 「UoW 和 BeginTransaction 关系？」→ UoW 更高一层（事务+DbContext+SaveChanges）；EF DbContext 本身就是 UoW；可脱离 ABP 用
- 「ApplicationService 怎么变成 API？」→ Auto API Controllers 约定生成，`[RemoteService(false)]` 关闭
- 「IDistributedEventBus 保证可靠吗？」→ 不保证；要 Outbox（发布侧）+ Inbox 幂等（消费侧）
- 「多租户隔离怎么选？」→ 共享表+TenantId / Schema / 独立库（按合规要求）；切换上下文 ≠ 授权
- 「ABP 后台任务默认持久化吗？」→ 不持久化，关键任务换 Hangfire/Quartz
