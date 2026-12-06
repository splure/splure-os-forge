namespace SplureOSForge.Pages;

public sealed class TweaksPage : TweakPage
{
    public TweaksPage() : base("Tweaks", "Tweaks",
        "Performance, latency and privacy tweaks. Switches show what's applied on this PC right now.") { }
}

public sealed class DebloatPage : TweakPage
{
    public DebloatPage() : base("Debloat", "Debloat",
        "Remove or bring back Microsoft apps and AI features.") { }
}

public sealed class CustomizePage : TweakPage
{
    public CustomizePage() : base("Customization", "Customize",
        "Theme, taskbar and Explorer settings.") { }
}
