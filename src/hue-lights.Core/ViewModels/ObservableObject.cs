using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace hue_lights.Core.ViewModels;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Meldt een wijziging; een lege naam betekent dat alle eigenschappen veranderd kunnen zijn.</summary>
    protected void Raise([CallerMemberName] string name = "") => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (!EqualityComparer<T>.Default.Equals(field, value))
        {
            field = value;
            Raise(name);
        }
    }
}

/// <summary>Een opdracht die altijd kan; knoppen gaan uit via een gebonden IsEnabled.</summary>
public sealed class RelayCommand(Action execute) : ICommand
{
    event EventHandler? ICommand.CanExecuteChanged { add { } remove { } }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => execute();
}
