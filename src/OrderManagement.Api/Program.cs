using System.ClientModel;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Consul;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.OpenApi;
using OpenAI;
using OrderManagement.Api.Data;

using OrderManagement.Api.Filters;
using OrderManagement.Api.HealthChecks;
using OrderManagement.Api.Messaging;
using OrderManagement.Api.Messaging.Consumers;
using OrderManagement.Api.Middleware;
using OrderManagement.Api.Middlewares;
using OrderManagement.Api.Services;
using OrderManagement.Api.Services.AI;
using OrderManagement.Api.Services.AI.MCP;
using OrderManagement.Api.Services.AI.RAG;
using OrderManagement.Api.Services.AI.RAG.Interfaces;
using OrderManagement.Api.Services.AI.RAG.Loaders;
using OrderManagement.Api.Services.AI.RAG.Models;
using OrderManagement.Api.Services.AI.RAG.Repositories;
using OrderManagement.Api.Services.AI.RAG.Services;
using OrderManagement.Api.Services.AI.Store;
using OrderManagement.Api.Services.AI.Workflows;
using OrderManagement.Api.Services.Orders;
using OrderManagement.Api.Settings;
using OrderManagement.Application.Services;
using OrderManagement.Infrastructure.Persistence;
using Serilog;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

var environment = builder.Environment.EnvironmentName;
Console.WriteLine($"当前环境: {environment}");



// DDD 数据库上下文
builder.Services.AddDbContext<OrderManagementDbContext>(options =>
{
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DddConnection"));
});

// 注册 DDD Repository
builder.Services.AddScoped<OrderManagement.Domain.Repositories.IOrderRepository, OrderManagement.Infrastructure.Repositories.OrderRepository>();




// Serilog 日志配置
builder.Host.UseSerilog((context, configuration) =>
{
    configuration
        .MinimumLevel.Information()
        .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
        .MinimumLevel.Override("Microsoft.EntityFrameworkCore", Serilog.Events.LogEventLevel.Warning)
        .Enrich.FromLogContext()
        .WriteTo.Console()
        .WriteTo.File(
            path: "logs/order-.log",
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 30,
            fileSizeLimitBytes: 10 * 1024 * 1024,
            rollOnFileSizeLimit: true
        );
});

// Add services to the container.

builder.Services.AddControllers();

// builder.Services.AddTransient<IOperationService,OperationService>();
// builder.Services.AddScoped<IOperationService, OperationService>();
// builder.Services.AddSingleton<IOperationService, OperationService>();

builder.Services.AddTransient<ITransientOperationService, OperationService>();

builder.Services.AddScoped<IScopedOperationService, OperationService>();

builder.Services.AddSingleton<ISingletonOperationService, OperationService>();

builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();

//注册订单配置
builder.Services.Configure<OrderSettings>(builder.Configuration.GetSection("OrderSettings"));

//注册EF Core
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString,npgsqlOptions => npgsqlOptions.UseVector()));

//注册全局异常
builder.Services.AddProblemDetails();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

//注册JWT认证
builder.Services.Configure<JwtSettings>(builder.Configuration.GetSection("Jwt"));

//注册内存缓存
builder.Services.AddMemoryCache();

//注册redis
var redisConnection = builder.Configuration
                          .GetConnectionString("Redis")
                      ?? throw new InvalidOperationException("Redis connection string missing");
// 注册 IDistributedCache，供原有缓存业务使用
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnection;
    options.InstanceName = "OrderManagement:";
});
// 注册 IConnectionMultiplexer，供 RAG Conversation Store 使用
builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    ConnectionMultiplexer.Connect(redisConnection));

//注册限流
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    
    // 测试环境放宽限制，生产环境保持每分钟 5 次
    var permitLimit = builder.Environment.IsEnvironment("Testing")
        ? 1000
        : 5;

    options.AddPolicy("order-api", httpcontext =>
    {
        var ipAddress = httpcontext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(partitionKey: ipAddress, factory =>
            new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });

});

//注册Cors
builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>     
    {
        policy.WithOrigins( 
                "http://localhost:5173",
                "http://localhost:3000")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

//注册HealthChecks
builder.Services.AddHealthChecks()
    .AddCheck("self", () => HealthCheckResult.Healthy("api is running"),
        tags: ["live"])
    .AddCheck<PostgreSqlHealthCheck>("PostgreSQL", tags: ["ready"])
    .AddCheck<RedisHealthCheck>("Redis", tags: ["ready"]);
    


var jwtSettings = builder.Configuration
                      .GetSection("Jwt")
                      .Get<JwtSettings>()
                  ?? throw    new InvalidOperationException("JWT 配置缺失");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey =
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(
                    System.Text.Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
            //允许时钟偏差
            ClockSkew = TimeSpan.FromSeconds(30),

            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.Name
        };
    });

// 注册授权策略
builder.Services.AddAuthorization(options =>
{
    // 只有 Admin 角色可以访问
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireRole("Admin"));

    // 必须拥有订单读取权限
    options.AddPolicy("OrderRead", policy =>
        policy.RequireClaim("permission", "order.read"));

    // 必须同时满足 Admin 角色和订单管理权限
    options.AddPolicy("OrderManage", policy =>
        policy.RequireRole("Admin")
            .RequireClaim("permission", "order.manage"));
});

// 3. 开启 DI 生命周期验证
builder.Host.UseDefaultServiceProvider(options =>
{
    options.ValidateScopes = true;
    options.ValidateOnBuild = true;
});

// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi

builder.Services.AddOpenApi(options =>
{
    // 解决不同命名空间下同名 DTO 的 Schema ID 冲突
    options.CreateSchemaReferenceId = type =>
    {
        // 保留框架默认不生成引用 ID 的类型
        var defaultId =
            Microsoft.AspNetCore.OpenApi.OpenApiOptions
                .CreateDefaultSchemaReferenceId(type);

        if (defaultId is null)
        {
            return null;
        }

        // 将命名空间加入 Schema ID
        var namespaceName = type.Type.Namespace?
            .Replace(".", "_");

        return string.IsNullOrEmpty(namespaceName)
            ? defaultId
            : $"{namespaceName}_{defaultId}";
    };

    // 1. 注册 JWT Bearer 安全认证方案
    options.AddDocumentTransformer((document, context, cancellationToken) =>
    {
        document.Components ??= new OpenApiComponents();

        document.Components.SecuritySchemes =
            new Dictionary<string, IOpenApiSecurityScheme>
            {
                ["Bearer"] = new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "请输入 JWT Access Token"
                }
            };

        return Task.CompletedTask;
    });

    // 2. 只给需要认证的接口添加 JWT 安全要求
    options.AddOperationTransformer((operation, context, cancellationToken) =>
    {
        var metadata = context.Description.ActionDescriptor.EndpointMetadata;

        // 没有 [Authorize] 的接口不需要 JWT
        var requiresAuthorization = metadata
            .OfType<IAuthorizeData>()
            .Any();

        // [AllowAnonymous] 接口不需要 JWT
        var allowsAnonymous = metadata
            .OfType<IAllowAnonymous>()
            .Any();

        if (requiresAuthorization && !allowsAnonymous)
        {
            operation.Security ??= [];

            operation.Security.Add(
                new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(
                        "Bearer",
                        context.Document)] = []
                });
        }

        return Task.CompletedTask;
    });
});

builder.Services.AddScoped<ActionLogFilter>();


//注册RabbitMQ配置
builder.Services.Configure<RabbitMqOptions>(
    builder.Configuration.GetSection("RabbitMQ"));

builder.Services.AddScoped<RabbitMqProducer>();


builder.Services.AddHostedService<OrderCreatedConsumer>();

//Repository
// builder.Services.AddScoped<IOrderRepository, OrderRepository>();

// 注册订单应用服务
builder.Services.AddScoped<OrderApplicationService>();

builder.Services.AddHealthChecks();

var consulAddress = builder.Configuration["Consul:Address"]!;

builder.Services.AddSingleton<IConsulClient>(_ =>
    new ConsulClient(config =>
    {
        config.Address = new Uri(consulAddress);
    }));

var enableConsul = builder.Configuration.GetValue<bool>(
    "Consul:Enabled");

if (enableConsul)
{
    builder.Services.AddHostedService<ConsulRegistrationService>();
}

if (builder.Environment.IsDevelopment())
{
    var envPath = Path.Combine(
        builder.Environment.ContentRootPath,
        ".env");

    if (!File.Exists(envPath))
    {
        throw new FileNotFoundException(
            $"没有找到 .env 文件：{envPath}");
    }

    DotNetEnv.Env.Load(envPath);

    // 重新添加环境变量配置源
    builder.Configuration.AddEnvironmentVariables();
}

// 注册AI配置
var aiSettings = builder.Configuration
    .GetSection(AISettings.SectionName)
    .Get<AISettings>() ?? throw    new InvalidOperationException("AI 配置缺失");

builder.Services.AddSingleton<IChatClient>(_ =>
{
    var client = new OpenAI.Chat.ChatClient(
        model: aiSettings.Model,
        credential: new System.ClientModel.ApiKeyCredential(
            aiSettings.ApiKey),
        options: new OpenAI.OpenAIClientOptions
        {
            Endpoint = new Uri(aiSettings.BaseUrl)
        });

    return client.AsIChatClient();
});

builder.Services.AddSingleton<InMemoryConversationStore>();

builder.Services.AddTransient<AIChatService>();

builder.Services.AddScoped<OrderTools>();

builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<ICurrentUser, CurrentUser>();

builder.Services.AddScoped<
    IOrderApprovalService,
    OrderApprovalService>();

builder.Services.AddSingleton<
    IDocumentLoader,
    TextDocumentLoader>();

builder.Services.AddSingleton<
    IDocumentChunker,
    DocumentChunker>();

builder.Services.AddScoped<
    IDocumentEmbeddingRepository,
    DocumentEmbeddingRepository>();

builder.Services.AddScoped<
    IRagRetrievalService,
    RagRetrievalService>();

builder.Services.AddScoped<
    IRagIngestionService,
    RagIngestionService>();

builder.Services.Configure<EmbeddingSettings>(
    builder.Configuration.GetSection(EmbeddingSettings.SectionName));

builder.Services.AddHttpClient<
    IEmbeddingService,
    OpenAiCompatibleEmbeddingService>();

builder.Services.AddScoped<
    IRagQaService,
    RagQaService>();

builder.Services.Configure<RagSettings>(
    builder.Configuration.GetSection(RagSettings.SectionName));

builder.Services.Configure<RerankSettings>(
    builder.Configuration.GetSection(RerankSettings.SectionName));

builder.Services.AddHttpClient<IRerankService, SiliconFlowRerankService>();

builder.Services.AddSingleton<
    IRagConversationStore,
    RedisRagConversationStore>();

builder.Services.AddScoped<OrderAgentService>();

builder.Services.AddMcpServer().WithHttpTransport(options => options.Stateless = true)
    .WithTools<OrderMcpTools>()
    .WithTools<RagMcpTools>();

builder.Services.AddScoped<RagMcpTools>();

builder.Services.AddScoped<IAgentActionStore, RedisAgentActionStore>();

builder.Services.AddScoped<OrderWorkflowService>();

builder.Services.AddScoped<MultiAgentService>();

var app = builder.Build();

app.MapMcp("/mcp").RequireAuthorization();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "OrderManagement API v1");
    });
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseExceptionHandler();

app.UseHttpsRedirection();
app.UseRouting();

app.UseCors("Frontend");

app.UseRateLimiter();

app.UseAuthentication();

// app.Use(async (context, next) =>
// {
//     var stopwatch = System.Diagnostics.Stopwatch.StartNew();
//
//     await next();
//
//     stopwatch.Stop();
//
//     Console.WriteLine(
//         $"[{context.Request.Method}] " +
//         $"{context.Request.Path} " +
//         $"StatusCode={context.Response.StatusCode} " +
//         $"Elapsed={stopwatch.ElapsedMilliseconds}ms");
// });

app.UseMiddleware<RequestTimingMiddleware>();

app.UseAuthorization();

app.MapControllers();

app.MapHealthChecks("/health/live", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("live")
});

app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapHealthChecks("/health");

app.Run();


public partial class Program { }