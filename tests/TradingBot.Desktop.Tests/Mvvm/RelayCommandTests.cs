using TradingBot.Desktop.Mvvm;

namespace TradingBot.Desktop.Tests.Mvvm;

public sealed class RelayCommandTests
{
    [Fact]
    public void CanExecute_WhenNotRunning_IsTrue()
    {
        var command = new RelayCommand(() => Task.CompletedTask);

        command.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task Execute_RunsTheSuppliedDelegate()
    {
        var completed = new TaskCompletionSource();
        bool wasCalled = false;
        var command = new RelayCommand(() =>
        {
            wasCalled = true;
            completed.SetResult();
            return Task.CompletedTask;
        });

        command.Execute(null);
        await completed.Task;

        wasCalled.Should().BeTrue();
    }

    [Fact]
    public async Task Execute_WhileAlreadyRunning_SecondCallIsANoOp()
    {
        var entered = new TaskCompletionSource();
        var gate = new TaskCompletionSource();
        int callCount = 0;
        var command = new RelayCommand(async () =>
        {
            Interlocked.Increment(ref callCount);
            entered.SetResult();
            await gate.Task;
        });

        command.Execute(null); // starts and awaits the gate
        await entered.Task; // deterministically wait for the first execution to actually start
        command.Execute(null); // should be ignored: CanExecute is false while running

        gate.SetResult();

        callCount.Should().Be(1);
    }

    [Fact]
    public async Task CanExecuteChanged_FiresAroundExecution()
    {
        var entered = new TaskCompletionSource();
        var exited = new TaskCompletionSource();
        var gate = new TaskCompletionSource();
        var command = new RelayCommand(async () =>
        {
            entered.SetResult();
            await gate.Task;
        });
        int raisedCount = 0;
        command.CanExecuteChanged += (_, _) =>
        {
            raisedCount++;
            if (raisedCount == 2)
            {
                exited.SetResult();
            }
        };

        command.Execute(null);
        await entered.Task;
        command.CanExecute(null).Should().BeFalse();

        gate.SetResult();
        await exited.Task;

        command.CanExecute(null).Should().BeTrue();
        raisedCount.Should().Be(2); // once entering execution, once leaving
    }
}
