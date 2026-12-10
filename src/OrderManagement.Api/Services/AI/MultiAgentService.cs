using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OrderManagement.Api.Services.AI.MCP;

namespace OrderManagement.Api.Services.AI;

public sealed class MultiAgentService(
    IChatClient chatClient,
    OrderTools orderTools,
    RagMcpTools ragTools,
    ILoggerFactory loggerFactory)
{
    public async Task<string> ChatAsync(
        string message,
        CancellationToken cancellationToken = default)
    {
        // 1. 创建订单专业 Agent
        var orderAgent = chatClient.AsAIAgent(
            name: "OrderAgent",
            description: "负责查询当前登录用户的订单状态、订单详情和订单数量。",
            instructions: """
                你是订单领域专家。
                你只能处理订单查询相关问题。
                需要订单数据时，必须调用提供的订单工具。
                只能查询当前登录用户自己的订单。
                不要猜测订单状态，不要编造订单数据。
                使用简体中文回答。
                不允许执行订单取消、修改或删除操作。
                """,
            tools:
            [
                AIFunctionFactory.Create(orderTools.GetOrderStatusAsync),
                AIFunctionFactory.Create(orderTools.GetOrderDetailAsync),
                AIFunctionFactory.Create(orderTools.GetMyOrderCountAsync)
            ],
            loggerFactory: loggerFactory);

        // 2. 创建知识库专业 Agent
        var knowledgeAgent = chatClient.AsAIAgent(
            name: "KnowledgeAgent",
            description: "负责检索订单管理知识库，解释业务规则和操作流程。",
            instructions: """
                你是订单管理知识库专家。
                你负责回答订单规则、业务流程和系统操作说明。
                遇到规则类问题，必须调用知识库搜索工具。
                回答必须以检索到的知识片段为依据。
                如果没有检索到相关资料，明确说明。
                不要编造业务规则。
                使用简体中文回答。
                """,
            tools:
            [
                AIFunctionFactory.Create(ragTools.SearchKnowledgeAsync)
            ],
            loggerFactory: loggerFactory);

        // 3. 将专业 Agent 包装成 Coordinator 可以调用的工具
        var orderAgentTool = orderAgent.AsAIFunction();
        var knowledgeAgentTool = knowledgeAgent.AsAIFunction();

        // 4. 创建协调 Agent
        var coordinatorAgent = chatClient.AsAIAgent(
            name: "CoordinatorAgent",
            description: "订单管理智能助手，负责协调订单专家和知识库专家。",
            instructions: """
                你是订单管理系统的总协调助手。

                你可以调用两个专业 Agent：

                1. OrderAgent：
                   查询当前登录用户的订单信息。

                2. KnowledgeAgent：
                   查询订单规则和业务知识。

                工作要求：
                - 用户询问订单状态时，调用 OrderAgent。
                - 用户询问业务规则时，调用 KnowledgeAgent。
                - 用户同时询问订单状态和业务规则时，可以调用两个 Agent。
                - 根据专业 Agent 返回的结果组织最终答案。
                - 不要编造订单数据和业务规则。
                - 不要声称已经执行订单取消操作。
                - 使用简体中文回答。
                """,
            tools:
            [
                orderAgentTool,
                knowledgeAgentTool
            ],
            loggerFactory: loggerFactory);

        // 5. Coordinator 自主决定调用哪些专业 Agent
        var response = await coordinatorAgent.RunAsync(
            message,
            cancellationToken: cancellationToken);

        return response.Text;
    }
}