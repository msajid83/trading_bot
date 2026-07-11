using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TradingBot.Desktop.Mvvm;

/// <summary>Minimal <see cref="INotifyPropertyChanged"/> base for view models. Hand-written
/// rather than taking a dependency on a full MVVM toolkit — the Desktop project's view-model
/// surface is small enough that a ~20-line base class is the simpler choice than a new
/// third-party package.</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
