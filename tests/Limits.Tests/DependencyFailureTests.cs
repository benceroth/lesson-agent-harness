using AtlasDesk.Harness.Approvals;
using AtlasDesk.Harness.Model;
using AtlasDesk.Harness.State;
using AtlasDesk.Sample;
using AtlasDesk.ScriptedModel;

namespace Limits.Tests;

/// <summary>A failing dependency must end the run with a specific, saved status, not an escaped exception.</summary>
public class DependencyFailureTests
{
    private const string SecretText = "synthetic-secret-in-exception";

    private sealed class ThrowingModel(Exception error) : IModelClient
    {
        public Task<ModelResponse> NextAsync(ModelRequest request, CancellationToken ct) => throw error;
    }

    private sealed class ThrowingApprover : IApprover
    {
        public Task<ApprovalDecision> ReviewAsync(ApprovalRequest request, CancellationToken ct) => throw new HttpRequestException(SecretText);
    }

    public static TheoryData<Exception> ProviderFailures => new()
    {
        new HttpRequestException(SecretText),
        new TaskCanceledException(SecretText), // what HttpClient throws when its own timeout fires
    };

    [Theory]
    [MemberData(nameof(ProviderFailures))]
    public async Task Model_failure_is_named_saved_and_does_not_leak_the_message(Exception error)
    {
        var sample = new SampleHarness();
        var store = new InMemoryRunStore();

        var result = await sample.CreateRunner(new ThrowingModel(error), ScriptedApprover.Deny(), store).RunAsync("model-down", "T-1001");

        Assert.Equal(RunStatus.ModelError, result.Status);
        Assert.Equal("model_error", result.StatusCode);
        Assert.False(result.IsSuccess);
        var saved = await store.LoadAsync("model-down");
        Assert.Equal(RunStatus.ModelError, saved!.Status);
        Assert.DoesNotContain(SecretText, saved.ToJson());
        Assert.Empty(sample.Executed);
    }

    [Fact]
    public async Task Approver_failure_fails_closed_with_a_named_status()
    {
        var sample = new SampleHarness();
        var store = new InMemoryRunStore();
        var model = new ScriptedModel([ScriptStep.ToolCall("send_customer_email", """{"ticket_id":"T-1001","body":"Reply"}""")]);

        var result = await sample.CreateRunner(model, new ThrowingApprover(), store).RunAsync("approver-down", "T-1001");

        Assert.Equal("approval_error", result.StatusCode);
        Assert.Equal(RunStatus.ApprovalError, (await store.LoadAsync("approver-down"))!.Status);
        Assert.Empty(sample.Ledger.Effects);
    }

    [Fact]
    public async Task Caller_cancellation_is_still_reported_to_the_caller()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new SampleHarness()
            .CreateRunner(new ThrowingModel(new HttpRequestException()), ScriptedApprover.Deny()).RunAsync("cancelled", "T-1001", cts.Token));
    }
}
