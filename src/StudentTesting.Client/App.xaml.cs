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
			Title = "Examiq"
		};
}
