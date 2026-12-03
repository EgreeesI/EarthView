using System;
using System.Windows.Markup;
using EarthView.Core;

namespace EarthView;

/// <summary>XAML: Text="{l:T search.header}"</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class TExtension : MarkupExtension
{
    public string Key { get; set; } = "";
    public TExtension() { }
    public TExtension(string key) { Key = key; }
    public override object ProvideValue(IServiceProvider serviceProvider) => Loc.T(Key);
}
