using System;
using EarthView.Core;

namespace EarthView;

/// <summary>Preklad v XAML: Text="{l:T layers.clouds}" (jazyk sa nastaví pred načítaním okna).</summary>
public sealed class TExtension : Avalonia.Markup.Xaml.MarkupExtension
{
    public TExtension(string key) => Key = key;
    public string Key { get; set; }
    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(Key);
}
