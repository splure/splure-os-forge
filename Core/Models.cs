using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace SplureToolkit.Core;

public sealed class TweakDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "Tweaks";
    public string Group { get; set; } = "General";
    public bool Default { get; set; }
    public bool CanRevert { get; set; } = true;
    public bool RequiresRestart { get; set; }
    public bool RestartExplorer { get; set; }
    public string? Warning { get; set; }
    public List<DetectRule> Detect { get; set; } = new();
    public List<TweakAction> Apply { get; set; } = new();
    public List<TweakAction> Revert { get; set; } = new();
}

public sealed class TweakAction
{
    public string Type { get; set; } = "";
    public string? Path { get; set; }
    public string? Name { get; set; }
    public string? Kind { get; set; }
    public JsonElement? Value { get; set; }
    public int? Start { get; set; }
    public string? Command { get; set; }
}

public sealed class DetectRule
{
    public string Type { get; set; } = "";
    public string? Path { get; set; }
    public string? Name { get; set; }
    public JsonElement? Value { get; set; }
    public int? Start { get; set; }
    public string? Command { get; set; }
}

public sealed class AppEntry
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Group { get; set; } = "Other";
    public string? Note { get; set; }
}

public sealed class ToolkitConfig
{
    public string BrandName { get; set; } = "Splure";
    public string UpdateRepo { get; set; } = "";
    public string Website { get; set; } = "";
    public string Github { get; set; } = "";
    public string DiscordClientId { get; set; } = "";
    public bool DiscordRpc { get; set; } = true;
}

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }

    protected void Raise(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class TweakItem : Observable
{
    public TweakItem(TweakDefinition def) => Def = def;

    public TweakDefinition Def { get; }
    public string Name => Def.Name;
    public string Description => Def.Description;
    public string Group => Def.Group;
    public string? Warning => Def.Warning;
    public bool HasWarning => !string.IsNullOrWhiteSpace(Def.Warning);
    public bool OneWay => !Def.CanRevert;

    private bool _isOn;
    public bool IsOn
    {
        get => _isOn;
        set { if (Set(ref _isOn, value)) Raise(nameof(IsInteractive)); }
    }

    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        set { if (Set(ref _isBusy, value)) Raise(nameof(IsInteractive)); }
    }

    public bool IsInteractive => !IsBusy && (Def.CanRevert || !IsOn);
}

public sealed class AppItem : Observable
{
    public AppItem(AppEntry entry) => Entry = entry;

    public AppEntry Entry { get; }
    public string Name => Entry.Name;
    public string Group => Entry.Group;
    public string? Note => Entry.Note;
    public bool HasNote => !string.IsNullOrWhiteSpace(Entry.Note);

    private bool _isSelected;
    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    private bool _isInstalled;
    public bool IsInstalled { get => _isInstalled; set => Set(ref _isInstalled, value); }

    private string _status = "";
    public string Status { get => _status; set => Set(ref _status, value); }
}
