namespace StudentTesting.Client;

public partial class App : Application
{
	private readonly IServiceProvider _services;

	public App(IServiceProvider services)
	{
		UserAppTheme = Preferences.Default.Get("appearance-theme", "Light") == "Dark" ? AppTheme.Dark : AppTheme.Light;
		InitializeComponent();
		_services = services;
	}

	protected override Window CreateWindow(IActivationState? activationState) =>
		new(_services.GetRequiredService<MainPage>())
		{
			Title = "Examiq · Assessment Studio",
            Width = Math.Min(1280, DeviceDisplay.Current.MainDisplayInfo.Width / DeviceDisplay.Current.MainDisplayInfo.Density - 64),
            Height = Math.Min(900, DeviceDisplay.Current.MainDisplayInfo.Height / DeviceDisplay.Current.MainDisplayInfo.Density - 80),
            MinimumWidth = 760, MinimumHeight = 600
		};
}
