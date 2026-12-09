using CommunityToolkit.Mvvm.ComponentModel;
using Extractor.Core;

namespace Extractor.App.ViewModels;

/// <summary>One button of the engine toggle.</summary>
public partial class EngineOption(IExtractor extractor) : ObservableObject
{
    public IExtractor Extractor { get; } = extractor;
    public string Name => Extractor.Name;

    [ObservableProperty] public partial bool IsSelected { get; set; }
}
