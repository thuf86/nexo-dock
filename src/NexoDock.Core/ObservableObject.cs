using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace NexoDock.Core;

/// <summary>Base de todos os modelos e view models: notifica apenas quando o valor muda de fato.</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        Raise(name);
        return true;
    }

    protected void Raise([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null) : System.Windows.Input.ICommand
{
    public RelayCommand(Action execute) : this(_ => execute()) { }
    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => execute(parameter);
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}

/// <summary>
/// Observa um grafo inteiro de modelos (propriedades aninhadas e coleções) e dispara um único evento.
/// É o que permite salvar e redesenhar a dock em tempo real sem que cada tela conheça a persistência.
/// </summary>
public sealed class GraphObserver : IDisposable
{
    private static readonly Dictionary<Type, PropertyInfo[]> Cache = [];
    private readonly HashSet<object> _tracked = new(ReferenceEqualityComparer.Instance);
    private readonly object _root;

    public event Action<object, string?>? Changed;

    public GraphObserver(object root)
    {
        _root = root;
        Attach(root);
    }

    private static PropertyInfo[] ChildrenOf(Type t)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(t, out var p)) return p;
            return Cache[t] = t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(x => x.GetIndexParameters().Length == 0 && x.CanRead
                    && x.GetCustomAttribute<JsonIgnoreAttribute>() is null
                    && (typeof(ObservableObject).IsAssignableFrom(x.PropertyType)
                        || typeof(INotifyCollectionChanged).IsAssignableFrom(x.PropertyType)))
                .ToArray();
        }
    }

    private void Attach(object? o)
    {
        if (o is null || !_tracked.Add(o)) return;
        if (o is INotifyPropertyChanged n and not INotifyCollectionChanged) n.PropertyChanged += OnProperty;
        if (o is INotifyCollectionChanged c)
        {
            c.CollectionChanged += OnCollection;
            foreach (var i in (IEnumerable)o) if (i is ObservableObject) Attach(i);
        }
        else foreach (var p in ChildrenOf(o.GetType())) Attach(p.GetValue(o));
    }

    private void OnProperty(object? s, PropertyChangedEventArgs e)
    {
        if (s is null) return;
        // Uma propriedade pode ter recebido um novo objeto aninhado.
        foreach (var p in ChildrenOf(s.GetType())) if (p.Name == e.PropertyName) Attach(p.GetValue(s));
        Changed?.Invoke(s, e.PropertyName);
    }

    private void OnCollection(object? s, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems is not null) foreach (var i in e.NewItems) if (i is ObservableObject) Attach(i);
        Changed?.Invoke(s!, null);
    }

    public void Dispose()
    {
        foreach (var o in _tracked)
        {
            if (o is INotifyCollectionChanged c) c.CollectionChanged -= OnCollection;
            else if (o is INotifyPropertyChanged n) n.PropertyChanged -= OnProperty;
        }
        _tracked.Clear();
    }

    public object Root => _root;
}
