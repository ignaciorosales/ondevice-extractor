using Extractor.App.ViewModels;

namespace Extractor.App.Views;

public partial class MainPage : ContentPage
{
    public MainPage(MainViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;

        // View-only polish: the result tiles slide in when a result arrives, scrolled into view on small screens.
        viewModel.PropertyChanged += async (_, e) =>
        {
            if (e.PropertyName != nameof(MainViewModel.HasResult) || !viewModel.HasResult) return;
            ResultPanel.Opacity = 0;
            ResultPanel.TranslationY = 24;
            await Task.WhenAll(
                ResultPanel.FadeToAsync(1, 220),
                ResultPanel.TranslateToAsync(0, 0, 320, Easing.CubicOut),
                Scroller.ScrollToAsync(ResultPanel, ScrollToPosition.End, true));
        };
    }
}
