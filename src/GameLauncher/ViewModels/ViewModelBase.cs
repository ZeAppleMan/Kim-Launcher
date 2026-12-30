using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace GameLauncher.ViewModels;

public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Nama kosong berarti semua properti berubah.</summary>
    protected void Notify([CallerMemberName] string name = "") => PropertyChanged?.Invoke(this, new(name));

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Notify(name);
        return true;
    }
}
