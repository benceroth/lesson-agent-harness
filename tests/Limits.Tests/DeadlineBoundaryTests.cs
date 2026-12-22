using AtlasDesk.Harness.Approvals;
using AtlasDesk.Harness.Limits;
using AtlasDesk.Harness.Model;
using AtlasDesk.Harness.State;
using AtlasDesk.Sample;
using AtlasDesk.ScriptedModel;
using Microsoft.Extensions.Time.Testing;

namespace Limits.Tests;

public class DeadlineBoundaryTests
{
    private sealed class StubbornModel(FakeTimeProvider clock) : IModelClient
    {
        public int Calls { get; private set; }
        public Task<ModelResponse> NextAsync(ModelRequest request, CancellationToken ct)
        {
            Calls++;
            clock.Advance(TimeSpan.FromHours(1));
            return new TaskCompletionSource<ModelResponse>().Task;
        }
    }

    private sealed class StubbornApprover(FakeTimeProvider clock) : IApprover
    {
        public int Calls { get; private set; }
        public Task<ApprovalDecision> ReviewAsync(ApprovalRequest request, CancellationToken ct)
        {
            Calls++;
            clock.Advance(TimeSpan.FromHours(1));
            return new TaskCompletionSource<ApprovalDecision>().Task;
        }
    }

    [Fact]
    public async Task Model_that_ignores_cancellation_cannot_hold_the_run_open()
    {
        var sample = new SampleHarness();
        var clock = new FakeTimeProvider();
        var model = new StubbornModel(clock);
        var result = await sample.CreateRunner(model, ScriptedApprover.Deny(),
            budget: new RunBudget { Deadline = TimeSpan.FromHours(1) }, clock: clock).RunAsync("deadline-model", "T-1001").WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(RunStatus.DeadlineExceeded, result.Status);
        Assert.Equal(1, model.Calls);
        Assert.Empty(sample.Ledger.Effects);
    }

    [Fact]
    public async Task Pending_approval_is_bounded_by_the_run_deadline()
    {
        var sample = new SampleHarness();
        var clock = new FakeTimeProvider();
        var approver = new StubbornApprover(clock);
        var model = new ScriptedModel([ScriptStep.ToolCall("send_customer_email", """{"ticket_id":"T-1001","body":"Approved reply"}""")]);
        var result = await sample.CreateRunner(model, approver,
            budget: new RunBudget { Deadline = TimeSpan.FromHours(1) }, clock: clock).RunAsync("deadline-approval", "T-1001").WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(RunStatus.DeadlineExceeded, result.Status);
        Assert.Equal(1, approver.Calls);
        Assert.Empty(sample.Ledger.Effects);
    }

    [Fact]
    public async Task Tool_timeout_cannot_extend_the_absolute_deadline()
    {
        var clock = new FakeTimeProvider();
        var tool = new DelegateTool("stubborn_read", (_, _) =>
        {
            clock.Advance(TimeSpan.FromHours(1));
            return new TaskCompletionSource<AtlasDesk.Harness.Tools.ToolResult>().Task;
        });
        var sample = new SampleHarness([tool]);
        var model = new ScriptedModel([new ScriptStep("""{"type":"tool_call","tool":"stubborn_read","args":{}}""")]);
        var result = await sample.CreateRunner(model, ScriptedApprover.Deny(),
            budget: new RunBudget { Deadline = TimeSpan.FromHours(1), ToolTimeout = TimeSpan.FromHours(2) }, clock: clock)
            .RunAsync("deadline-tool", "T-1001").WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(RunStatus.DeadlineExceeded, result.Status);
        Assert.Equal(1, tool.Calls);
    }
}
