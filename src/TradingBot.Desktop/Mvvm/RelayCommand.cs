using System.Windows.Input;

namespace TradingBot.Desktop.Mvvm;

/// <summary>Minimal <see cref="ICommand"/> for an asynchronous, parameterless action with a
/// simple "not already running" can-execute guard — enough for this stage's single Refresh
/// command without pulling in a full MVVM toolkit.</summary>
public sealed class RelayCommand(Func<Task> executeAsync) : ICommand
{
    private bool _isExecuting;

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_isExecuting;

    public async void Execute(object? parameter)
    {
        if (_isExecuting)
        {
            return;
        }

        _isExecuting = true;
        RaiseCanExecuteChanged();

        try
        {
            await executeAsync().ConfigureAwait(true);
        }
        finally
        {
            _isExecuting = false;
            RaiseCanExecuteChanged();
        }
    }

    private void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
