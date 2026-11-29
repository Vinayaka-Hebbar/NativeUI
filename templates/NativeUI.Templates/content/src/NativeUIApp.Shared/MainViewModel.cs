using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace NativeUIApp;

/// <summary>
/// ViewModel for <see cref="MainView"/>.
/// </summary>
public sealed class MainViewModel : INotifyPropertyChanged
{
    private string _name = string.Empty;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainViewModel"/> class.
    /// </summary>
    public MainViewModel()
    {
        ResetCommand = new RelayCommand(() => Name = string.Empty);
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Gets or sets the user's name.
    /// </summary>
    public string Name
    {
        get => _name;
        set
        {
            if (string.Equals(_name, value, StringComparison.Ordinal))
            {
                return;
            }

            _name = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Greeting));
        }
    }

    /// <summary>
    /// Gets the greeting message derived from <see cref="Name"/>.
    /// </summary>
    public string Greeting => string.IsNullOrWhiteSpace(_name)
        ? "Welcome to NativeUI."
        : $"Hello, {_name}!";

    /// <summary>
    /// Gets the command that clears <see cref="Name"/>.
    /// </summary>
    public ICommand ResetCommand { get; }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private sealed class RelayCommand(Action execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => execute();
    }
}
