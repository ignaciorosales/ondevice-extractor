using Microsoft.Extensions.DependencyInjection;

namespace Extractor.App;

public partial class App : Application
{
	public App()
	{
		InitializeComponent();
		UserAppTheme = AppTheme.Dark; // the page is designed dark-only; keeps Entry text and system bars in step
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		return new Window(new AppShell());
	}
}