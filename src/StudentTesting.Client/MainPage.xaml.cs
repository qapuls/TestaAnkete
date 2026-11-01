using System.Text;
using System.Runtime.CompilerServices;
using ClosedXML.Excel;
using StudentTesting.Client.Services;
#if ANDROID
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;
#endif

namespace StudentTesting.Client;

public partial class MainPage : ContentPage
{
    private readonly ApiClient _api;
    private readonly DemoWorkspace _demo;
    private readonly EntraSignInService _entra;
    private DemoUser? _demoUser;
    private readonly Dictionary<Guid, string?> _answers = [];
    private AttemptInProgress? _attempt;
    private AttemptResult? _currentResult;
    private InviteCreated? _latestInvite;
    private string? _role;
    private string? _authProvider;
    private bool _demoMode;
    private bool _startupLoaded;
    private int _questionIndex;
    private IDispatcherTimer? _timer;
    private CancellationTokenSource? _saveDebounce;
    private Label? _statusLabel;
    private Border? _statusBanner;
    private Label? _timerLabel;
    private bool _navigationVisible;
    private string _activeSection = "Overview";
    private string? _displayName;
    private Grid? _roleCardsGrid;
    private bool _animateNextPage;
    private bool _demoSignInInProgress;
    private readonly ConditionalWeakTable<Button, object> _feedbackButtons = new();
    private readonly ConditionalWeakTable<Layout, object> _localizedLayouts = new();

    public MainPage(ApiClient api, DemoWorkspace demo, EntraSignInService entra)
    {
        InitializeComponent();
        _api = api;
        _demo = demo;
        _entra = entra;
        SidebarSignOutButton.Clicked += (_, _) => SignOut();
        LocalizeTree(SidebarSignOutButton);
        PageContent.ChildAdded += (_, args) =>
        {
            if (args.Element is View view)
                LocalizeTree(view);
            if (_animateNextPage)
            {
                _animateNextPage = false;
                _ = PageContent.FadeToAsync(1, 140, Easing.CubicOut);
            }
        };
        ModalContent.ChildAdded += (_, args) =>
        {
            if (args.Element is View view)
                LocalizeTree(view);
        };
        DesktopNavigation.ChildAdded += (_, args) =>
        {
            if (args.Element is View view)
                LocalizeTree(view);
        };
        MobileNavigation.ChildAdded += (_, args) =>
        {
            if (args.Element is View view)
                LocalizeTree(view);
        };
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        var showSidebar = _navigationVisible && width >= 820;
        var showMobileNavigation = _navigationVisible && width < 820;
        AppLayout.ColumnDefinitions[0].Width = showSidebar ? new GridLength(252) : new GridLength(0);
        DesktopSidebar.IsVisible = showSidebar;
        MobileNavigationScroll.IsVisible = showMobileNavigation;
        if (width < 620)
            PageContent.Padding = new Thickness(18, 18, 18, 36);
        else
            PageContent.Padding = new Thickness(42, 28, 42, 48);
        if (_roleCardsGrid is not null)
            ConfigureRoleCards(width);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_startupLoaded)
            return;
        _startupLoaded = true;
        try
        {
            _demo.Initialize();
            ExamiqLocalization.Initialize();
            ApplySavedTheme();
            if (!_api.HasBaseAddress)
            {
                var savedAddress = Preferences.Default.Get("api-base-url", string.Empty);
                if (!string.IsNullOrWhiteSpace(savedAddress))
                    await _api.ConfigureAsync(savedAddress);
            }

            var token = await SecureStorage.Default.GetAsync("access-token");
            if (string.IsNullOrWhiteSpace(token))
            {
                if (_api.HasBaseAddress)
                    RenderLogin();
                else
                    RenderWelcome();
                return;
            }

            _role = await SecureStorage.Default.GetAsync("user-role");
            _authProvider = await SecureStorage.Default.GetAsync("auth-provider");
            _displayName = await SecureStorage.Default.GetAsync("user-name");
            _api.SetAccessToken(token);
            await LoadHomeAsync();
        }
        catch (Exception)
        {
            RenderWelcome();
            AddStatus();
            SetStatus("Examiq could not open its saved demo data. Your data has not been reset. Try again later or contact support.", Colors.IndianRed);
        }
    }

    private void RenderWelcome()
    {
        _demoMode = false;
        SetNavigationVisible(false);
        ClearContent();
        AddBrandHeader();
        var welcomeControls = new HorizontalStackLayout
        {
            Spacing = 4,
            HorizontalOptions = LayoutOptions.End,
            Margin = new Thickness(0, 0, 0, 10)
        };
        foreach (var language in ExamiqLocalization.SupportedLanguages)
        {
            var languageButton = new Button
            {
                Text = language,
                Padding = new Thickness(10, 5),
                MinimumHeightRequest = 36,
                MinimumWidthRequest = 42,
                CornerRadius = 9,
                Style = (Style)Application.Current!.Resources[
                    ExamiqLocalization.CurrentLanguage == language ? "PrimaryAction" : "TextAction"]
            };
            languageButton.Clicked += (_, _) =>
            {
                ExamiqLocalization.SetLanguage(language);
                RenderWelcome();
            };
            welcomeControls.Add(languageButton);
        }
        var currentTheme = Preferences.Default.Get("appearance-theme", "Light");
        var themeButton = SecondaryButton(currentTheme == "Light" ? "Light" : "Dark");
        themeButton.Padding = new Thickness(12, 5);
        themeButton.MinimumHeightRequest = 36;
        themeButton.Clicked += (_, _) =>
        {
            SetTheme(currentTheme == "Light" ? "Dark" : "Light");
            RenderWelcome();
        };
        welcomeControls.Add(themeButton);
        PageContent.Add(welcomeControls);
        AddHero("Exams, made clearer.", "A focused assessment app for students and educators. Start with a complete offline demo or connect to your institution.");

        var highlights = new Grid { ColumnSpacing = 10, Margin = new Thickness(0, 2, 0, 4) };
        highlights.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        highlights.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        highlights.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        highlights.Add(WelcomeHighlight("01", "Timed tests"), 0);
        highlights.Add(WelcomeHighlight("02", "Instant results"), 1);
        highlights.Add(WelcomeHighlight("03", "Private demo"), 2);
        PageContent.Add(highlights);

        var card = CreateCard();
        card.Add(new Label { Text = "Choose how to continue", Style = (Style)Application.Current!.Resources["SectionTitle"] });
        var demo = PrimaryButton("Try Demo");
        demo.Clicked += (_, _) => RenderDemoLogin();
        card.Add(demo);
        card.Add(new Label
        {
            Text = "No server or internet required. Demo accounts, tests and results stay on this device.",
            Style = (Style)Application.Current.Resources["MutedText"]
        });
        var institution = SecondaryButton("Connect to Institution");
        institution.Clicked += (_, _) =>
        {
            if (_api.HasBaseAddress)
                RenderLogin();
            else
                RenderConnectionSettings();
        };
        card.Add(institution);
        PageContent.Add(card);
        AddStatus();
        AddFootnote("Demo data stays on this device and does not sync to your institution or other devices.");
    }

    private static View WelcomeHighlight(string number, string title)
    {
        var layout = new VerticalStackLayout { Spacing = 5 };
        layout.Add(new Label { Text = number, Style = (Style)Application.Current!.Resources["Eyebrow"] });
        layout.Add(new Label { Text = title, Style = (Style)Application.Current.Resources["FieldLabel"] });
        return layout;
    }

    private void RenderConnectionSettings()
    {
        SetNavigationVisible(false);
        ClearContent();
        AddBrandHeader("INSTITUTION CONNECTION");
        AddHero("Connect your institution.", "Use the secure Examiq connection address provided by your school or university.");
        var card = CreateCard();
        card.Add(new Label { Text = "Institution API address", Style = (Style)Application.Current!.Resources["FieldLabel"] });
        var address = new Entry
        {
            Placeholder = "https://examiq.your-institution.edu",
            Keyboard = Keyboard.Url,
            Text = Preferences.Default.Get("api-base-url", string.Empty)
        };
        card.Add(address);
        card.Add(new Label
        {
            Text = "No address yet? Ask your institution administrator. Examiq does not connect to a demo or placeholder server.",
            Style = (Style)Application.Current.Resources["MutedText"]
        });
        AddStatus();
        var connect = PrimaryButton("Continue");
        connect.Clicked += async (_, _) =>
        {
            var originalText = connect.Text;
            connect.IsEnabled = false;
            connect.Text = T("Connecting…");
            try
            {
                await _api.ConfigureAsync(address.Text ?? string.Empty);
                RenderLogin();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, Colors.IndianRed);
            }
            finally
            {
                connect.Text = originalText;
                connect.IsEnabled = true;
            }
        };
        card.Add(connect);
        PageContent.Add(card);
        AddActionLink("Back", RenderWelcome);
    }

    private void RenderLogin()
    {
        SetNavigationVisible(false);
        ClearContent();
        AddBrandHeader("INSTITUTION SIGN IN");
        AddHero("Welcome back.", "Sign in with your individual institution account to continue.");
        var card = CreateCard();
        card.Add(new Label { Text = $"Connected server  ·  {_api.BaseAddress}", Style = (Style)Application.Current!.Resources["MutedText"] });
        card.Add(new Label { Text = "Institution account", Style = (Style)Application.Current.Resources["SectionTitle"] });
        card.Add(new Label { Text = "Email", Style = (Style)Application.Current.Resources["FieldLabel"] });
        var email = new Entry { Placeholder = "name@institution.edu", Keyboard = Keyboard.Email, ReturnType = ReturnType.Next };
        card.Add(email);
        card.Add(new Label { Text = "Password", Style = (Style)Application.Current.Resources["FieldLabel"] });
        var password = new Entry { Placeholder = "Your password", IsPassword = true, ReturnType = ReturnType.Go };
        card.Add(password);
        AddStatus();
        var login = PrimaryButton("Sign in");
        login.Clicked += async (_, _) =>
        {
            var originalText = login.Text;
            login.IsEnabled = false;
            login.Text = T("Signing in…");
            try
            {
                var response = await _api.LoginAsync(email.Text ?? string.Empty, password.Text ?? string.Empty);
                await CompleteSignInAsync(response, "local");
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, Colors.IndianRed);
            }
            finally
            {
                login.Text = originalText;
                login.IsEnabled = true;
            }
        };
        card.Add(login);
        PageContent.Add(card);
        AddSectionCaption("OR SIGN IN WITH YOUR INSTITUTION ACCOUNT");
        var entraCard = CreateCard();
        entraCard.Add(new Label { Text = "Microsoft 365 / Entra ID", Style = (Style)Application.Current!.Resources["SectionTitle"] });
        entraCard.Add(new Label
        {
            Text = "Use the tenant and application IDs provided by your institution. No Microsoft password is stored in this app.",
            Style = (Style)Application.Current.Resources["MutedText"]
        });
        var tenantId = new Entry
        {
            Placeholder = "Microsoft Entra tenant ID",
            Text = Preferences.Default.Get("entra-tenant-id", string.Empty)
        };
        var clientId = new Entry
        {
            Placeholder = "Public client application ID",
            Text = Preferences.Default.Get("entra-client-id", string.Empty)
        };
        entraCard.Add(Field("Tenant ID", tenantId));
        entraCard.Add(Field("Application (client) ID", clientId));
        var microsoftButton = PrimaryButton("Continue with Microsoft 365");
        microsoftButton.Clicked += async (_, _) => await SignInWithMicrosoftAsync(tenantId.Text, clientId.Text, microsoftButton);
        entraCard.Add(microsoftButton);
        PageContent.Add(entraCard);
        AddActionLink("Change institution address", () =>
        {
            _api.ClearBaseAddress();
            RenderConnectionSettings();
        });
        AddFootnote("Local accounts are created by a system administrator. Student self-registration uses an assigned institution Microsoft account.");
        var demo = SecondaryButton("Try Demo");
        demo.Clicked += (_, _) => RenderDemoLogin();
        PageContent.Add(demo);
    }

    private async Task SignInWithMicrosoftAsync(string? tenantText, string? clientText, Button button)
    {
        if (!Guid.TryParse(tenantText, out var tenantId) || !Guid.TryParse(clientText, out var clientId))
        {
            SetStatus("Enter the tenant ID and public application client ID from your institution.", Colors.IndianRed);
            return;
        }

        Preferences.Default.Set("entra-tenant-id", tenantId.ToString("D"));
        Preferences.Default.Set("entra-client-id", clientId.ToString("D"));
        var originalText = button.Text;
        button.IsEnabled = false;
        button.Text = T("Signing in…");
        try
        {
            SetStatus("Waiting for Microsoft sign-in approval...", (Color)Application.Current!.Resources["Gray600"]);
            var authentication = await _entra.SignInWithDeviceCodeAsync(
                tenantId.ToString("D"),
                clientId.ToString("D"),
                async deviceCode => await MainThread.InvokeOnMainThreadAsync(
                    async () => await ShowInfoDialogAsync("Complete Microsoft sign-in", deviceCode.Message, "Continue")));
            var response = await _api.ExchangeMicrosoftTokenAsync(authentication.IdToken);
            await CompleteSignInAsync(response, "entra");
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message, Colors.IndianRed);
        }
        finally
        {
            button.Text = originalText;
            button.IsEnabled = true;
        }
    }

    private async Task CompleteSignInAsync(LoginResponse response, string provider)
    {
        _api.SetAccessToken(response.AccessToken);
        await SecureStorage.Default.SetAsync("access-token", response.AccessToken);
        await SecureStorage.Default.SetAsync("user-role", response.Role);
        await SecureStorage.Default.SetAsync("auth-provider", provider);
        await SecureStorage.Default.SetAsync("user-name", response.DisplayName);
        _role = response.Role;
        _displayName = response.DisplayName;
        _authProvider = provider;
        _demoMode = false;
        _demoUser = null;
        _roleCardsGrid = null;
        _activeSection = "Overview";
        await LoadHomeAsync();
    }

    private void RenderDemoLogin()
    {
        RenderDemoRolePicker();
    }

    private void RenderDemoRolePicker()
    {
        SetNavigationVisible(false);
        _timer?.Stop();
        _attempt = null;
        _demoMode = true;
        _role = null;
        _api.SetAccessToken(null);
        ClearContent();
        AddBrandHeader("OFFLINE DEMO");
        AddHero("Choose a demo account.", "Select a role to open its workspace. No email or password is needed.");
        AddNotice("Demo activity is saved locally on this device and is not shared or synchronized.");

        _roleCardsGrid = new Grid { ColumnSpacing = 14, RowSpacing = 14 };
        ConfigureRoleCards(Width);
        var roles = new (string Role, string Title, string Detail, string Icon, string Accent)[]
        {
            (Roles.Student, "Student", "Take assigned tests, track scores and review answers.", "ST", "#2B67D1"),
            (Roles.Teacher, "Teacher / Observer", "Review student outcomes and export results.", "TE", "#138577"),
            (Roles.TestAdministrator, "Test Administrator", "Create tests, import Excel and issue QR invites.", "TA", "#A76512"),
            (Roles.SystemAdministrator, "System Administrator", "Explore all demo administration features.", "SA", "#7655B5")
        };
        for (var index = 0; index < roles.Length; index++)
        {
            var item = roles[index];
            var roleCard = CreateCard();
            var intro = new HorizontalStackLayout { Spacing = 12 };
            intro.Add(new Border
            {
                WidthRequest = 46,
                HeightRequest = 46,
                StrokeThickness = 0,
                BackgroundColor = Color.FromArgb(item.Accent),
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
                Content = new Label
                {
                    Text = item.Icon,
                    TextColor = Colors.White,
                    FontAttributes = FontAttributes.Bold,
                    HorizontalTextAlignment = TextAlignment.Center,
                    VerticalTextAlignment = TextAlignment.Center
                }
            });
            var copy = new VerticalStackLayout { Spacing = 5, VerticalOptions = LayoutOptions.Center };
            copy.Add(new Label { Text = item.Title, Style = (Style)Application.Current!.Resources["SectionTitle"] });
            copy.Add(new Label { Text = item.Detail, Style = (Style)Application.Current.Resources["MutedText"] });
            intro.Add(copy);
            roleCard.Add(intro);
            var enter = PrimaryButton($"Continue as {item.Title}");
            Func<Task> enterRole = () => EnterDemoUserAsync(_demo.GetDemoUserForRole(item.Role));
            enter.Clicked += async (_, _) =>
                await RunButtonOperationAsync(enter, "Loading…", enterRole);
            roleCard.Add(enter);
            roleCard.GestureRecognizers.Add(new TapGestureRecognizer
            {
                Command = new Command(async () =>
                    await RunButtonOperationAsync(enter, "Loading…", enterRole))
            });
            _roleCardsGrid.Add(roleCard, index % Math.Max(1, _roleCardsGrid.ColumnDefinitions.Count), index / Math.Max(1, _roleCardsGrid.ColumnDefinitions.Count));
        }
        PageContent.Add(_roleCardsGrid);
        ConfigureRoleCards(Width);
        var createStudent = SecondaryButton("Create a local demo student");
        createStudent.Clicked += (_, _) => RenderDemoStudentRegistration();
        PageContent.Add(createStudent);
        AddActionLink("Back to Welcome", RenderWelcome);
    }

    private void ConfigureRoleCards(double width)
    {
        if (_roleCardsGrid is null)
            return;
        var columns = width >= 760 ? 2 : 1;
        _roleCardsGrid.ColumnDefinitions.Clear();
        _roleCardsGrid.RowDefinitions.Clear();
        for (var column = 0; column < columns; column++)
            _roleCardsGrid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        var count = _roleCardsGrid.Children.Count;
        var rows = Math.Max(4 / columns, (int)Math.Ceiling(count / (double)columns));
        for (var row = 0; row < rows; row++)
            _roleCardsGrid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        for (var index = 0; index < count; index++)
        {
            _roleCardsGrid.SetRow(_roleCardsGrid.Children[index], index / columns);
            _roleCardsGrid.SetColumn(_roleCardsGrid.Children[index], index % columns);
        }
    }

    private void RenderDemoStudentRegistration()
    {
        SetNavigationVisible(false);
        _roleCardsGrid = null;
        ClearContent();
        AddBrandHeader("OFFLINE DEMO");
        AddHero("Create a demo student.", "This optional account is stored only on this device. It is not an institution account.");
        var registration = CreateCard();
        var name = new Entry { Placeholder = "Full name" };
        var email = new Entry { Placeholder = "Email", Keyboard = Keyboard.Email };
        var password = new Entry { Placeholder = "12+ characters with mixed character types", IsPassword = true };
        var confirmPassword = new Entry { Placeholder = "Confirm password", IsPassword = true };
        registration.Add(Field("Name", name));
        registration.Add(Field("Email", email));
        registration.Add(Field("Password", password));
        registration.Add(Field("Confirm password", confirmPassword));
        AddStatus();
        var create = PrimaryButton("Create demo student");
        create.Clicked += async (_, _) =>
        {
            if (!string.Equals(password.Text, confirmPassword.Text, StringComparison.Ordinal))
            {
                SetStatus("The passwords do not match.", Colors.IndianRed);
                return;
            }
            var originalText = create.Text;
            create.IsEnabled = false;
            create.Text = T("Working…");
            try
            {
                var user = _demo.RegisterStudent(name.Text ?? string.Empty, email.Text ?? string.Empty, password.Text ?? string.Empty);
                await EnterDemoUserAsync(user);
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, Colors.IndianRed);
            }
            finally
            {
                create.Text = originalText;
                create.IsEnabled = true;
            }
        };
        registration.Add(create);
        PageContent.Add(registration);
        AddActionLink("Back to demo accounts", RenderDemoRolePicker);
    }

    private async Task EnterDemoUserAsync(DemoUser user)
    {
        if (_demoSignInInProgress)
            return;
        _demoSignInInProgress = true;
        try
        {
            _demoMode = true;
            _api.SetAccessToken(null);
            _demoUser = user;
            _role = user.Role;
            _displayName = user.Name;
            _roleCardsGrid = null;
            _activeSection = "Overview";
            if (_role == Roles.Student)
            {
                var activeAttempt = _demo.GetActiveAttempt(user.Id);
                if (activeAttempt is not null)
                {
                    RenderAttempt(activeAttempt);
                    return;
                }
                await LoadStudentHomeAsync();
                return;
            }
            await LoadStaffHomeAsync();
        }
        finally
        {
            _demoSignInInProgress = false;
        }
    }

    private async Task LoadHomeAsync()
    {
        try
        {
            if (_role == Roles.Student)
            {
                var active = await _api.GetActiveAttemptAsync();
                if (active is not null)
                {
                    RenderAttempt(active);
                    return;
                }
                await LoadStudentHomeAsync();
            }
            else if (_role is Roles.SystemAdministrator or Roles.TestAdministrator or Roles.Teacher)
            {
                await LoadStaffHomeAsync();
            }
            else
            {
                throw new InvalidOperationException("The account has an unsupported role. Contact an administrator.");
            }
        }
        catch (Exception exception)
        {
            RenderLogin();
            SetStatus(exception.Message, Colors.IndianRed);
        }
    }

    private async Task LoadStudentHomeAsync()
    {
        SetNavigationVisible(true);
        ClearContent();
        AddBrandHeader(_demoMode ? "DEMO · STUDENT" : "STUDENT");
        AddHero(_activeSection switch
        {
            "Tests" => "Your tests.",
            "Results" => "Your results.",
            _ => "Your learning space."
        }, _activeSection switch
        {
            "Tests" => "Open an assigned assessment or redeem an invitation code.",
            "Results" => "Review your scores and revisit submitted answers.",
            _ => "See what's next, continue an assigned test and keep track of your progress."
        });
        if (_demoMode)
            AddNotice($"Signed in as {_demoUser?.Name ?? "Demo Student"} · Local sample data · Not synchronized.");

        var studentId = (_demoUser ?? _demo.GetDemoUserForRole(Roles.Student)).Id;
        var quizzes = _demoMode
            ? _demo.GetAvailableQuizzes(studentId)
            : await _api.GetQuizzesAsync();
        var results = _demoMode
            ? _demo.GetResults(studentId).Select(result => new AttemptSummary(
                result.AttemptId, result.QuizId, result.QuizTitle, result.StartedAtUtc,
                result.SubmittedAtUtc, result.Score, result.QuestionCount)).ToArray()
            : await _api.GetMyResultsAsync();

        if (_activeSection == "Overview")
        {
            AddStats(quizzes.Count, results.Count, null);
            AddQuickLinkCard("Tests", "Find an assigned test or enter a QR invitation.", "Open tests");
            AddQuickLinkCard("Results", "Review scores and see which answers need another look.", "View results");
            return;
        }

        if (_activeSection == "Tests")
        {
            AddSectionCaption("JOIN A TEST");
            var inviteCard = CreateCard();
            inviteCard.Add(new Label { Text = "Invitation code", Style = (Style)Application.Current!.Resources["FieldLabel"] });
            var tokenEntry = new Entry { Placeholder = "Paste the code from your QR invitation", AutomationId = "invite-token" };
            inviteCard.Add(tokenEntry);
            var inviteActions = new HorizontalStackLayout { Spacing = 10 };
            var redeemButton = PrimaryButton("Redeem code");
            redeemButton.HorizontalOptions = LayoutOptions.Fill;
            redeemButton.Clicked += async (_, _) =>
                await RunButtonOperationAsync(redeemButton, "Working…", () => RedeemInviteAsync(tokenEntry.Text ?? string.Empty));
            inviteActions.Add(redeemButton);
#if ANDROID
            var scanButton = SecondaryButton("Scan QR");
            scanButton.HorizontalOptions = LayoutOptions.Fill;
            scanButton.Clicked += async (_, _) =>
                await RunButtonOperationAsync(scanButton, "Working…", () => ScanInviteAsync(tokenEntry));
            inviteActions.Add(scanButton);
#else
            inviteActions.Add(new Label
            {
                Text = "Scan the QR code with a phone camera, then paste its invitation code here.",
                Style = (Style)Application.Current!.Resources["MutedText"],
                VerticalTextAlignment = TextAlignment.Center,
                WidthRequest = 230
            });
#endif
            inviteCard.Add(inviteActions);
            AddStatus();
            PageContent.Add(inviteCard);

            AddSectionCaption("AVAILABLE TESTS");
            if (quizzes.Count == 0)
                PageContent.Add(new Label { Text = "No tests available. Redeem an invitation code to unlock an assigned test.", Style = (Style)Application.Current!.Resources["MutedText"] });
            foreach (var quiz in quizzes)
                AddStudentQuizCard(quiz);
            return;
        }

        AddStudentResults(results);
    }

    private void AddStudentResults(IReadOnlyList<AttemptSummary> results)
    {
        AddSectionCaption("YOUR RESULTS");
        if (results.Count == 0)
            AddFootnote("Completed tests and scores will appear here.");
        foreach (var result in results.OrderByDescending(item => item.SubmittedAtUtc))
        {
            var resultCard = CreateCard();
            resultCard.Add(new Label { Text = result.QuizTitle, Style = (Style)Application.Current!.Resources["SectionTitle"] });
            resultCard.Add(new Label
            {
                Text = $"{result.Score} / {result.QuestionCount} correct  ·  {result.SubmittedAtUtc.LocalDateTime:g}",
                Style = (Style)Application.Current.Resources["MutedText"]
            });
            var review = SecondaryButton("Review answers");
            review.Clicked += async (_, _) =>
                await RunButtonOperationAsync(review, "Loading…", () => ShowResultAsync(result.AttemptId));
            resultCard.Add(review);
            PageContent.Add(resultCard);
        }
    }

    private void AddQuickLinkCard(string section, string description, string actionLabel)
    {
        var card = CreateCard();
        card.Add(new Label { Text = T(section), Style = (Style)Application.Current!.Resources["SectionTitle"] });
        card.Add(new Label { Text = description, Style = (Style)Application.Current.Resources["MutedText"] });
        var open = SecondaryButton(actionLabel);
        open.Clicked += async (_, _) => await NavigateToSectionAsync(section);
        card.Add(open);
        PageContent.Add(card);
    }

    private void AddStudentQuizCard(QuizSummary quiz)
    {
        var card = CreateCard();
        card.Add(new Label { Text = quiz.Title, Style = (Style)Application.Current!.Resources["SectionTitle"] });
        card.Add(new Label { Text = $"{quiz.QuestionCount} questions  ·  {quiz.DurationMinutes} min  ·  Up to {quiz.MaxAttempts} attempt(s)", Style = (Style)Application.Current.Resources["MutedText"] });
        if (quiz.RequiresInvitation)
            card.Add(new Label { Text = "INVITATION VERIFIED", Style = (Style)Application.Current.Resources["Eyebrow"] });
        var start = PrimaryButton("Start test");
        start.Clicked += async (_, _) =>
            await RunButtonOperationAsync(start, "Loading…", () => StartAttemptAsync(quiz.Id));
        card.Add(start);
        PageContent.Add(card);
    }

    private async Task RedeemInviteAsync(string token)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(token))
                throw new InvalidOperationException("Enter the code from your QR invitation.");
            var redeemed = _demoMode
                ? _demo.RedeemInvite(token, (_demoUser ?? _demo.GetDemoUserForRole(Roles.Student)).Id)
                : await _api.RedeemInviteAsync(token);
            await LoadStudentHomeAsync();
            SetStatus($"Invitation accepted: {redeemed.QuizTitle}.", Color.FromArgb("#15734B"));
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message, Colors.IndianRed);
        }
    }

#if ANDROID
    private async Task ScanInviteAsync(Entry tokenEntry)
    {
        if (!ZXing.Net.Maui.BarcodeScanning.IsSupported)
        {
            SetStatus("This device does not have a supported camera. Paste the invitation code instead.", Colors.IndianRed);
            return;
        }
        var permission = await Permissions.RequestAsync<Permissions.Camera>();
        if (permission != PermissionStatus.Granted)
        {
            SetStatus("Camera permission is needed to scan an invitation QR code.", Colors.IndianRed);
            return;
        }

        ClearContent();
        AddBrandHeader("QR SCANNER");
        AddHero("Scan invitation.", "Hold the QR code inside the frame.");
        var scanner = new CameraBarcodeReaderView
        {
            HeightRequest = 360,
            Options = new BarcodeReaderOptions
            {
                Formats = BarcodeFormats.TwoDimensional,
                AutoRotate = true,
                Multiple = false
            }
        };
        scanner.BarcodesDetected += async (_, eventArgs) =>
        {
            var value = eventArgs.Results.FirstOrDefault()?.Value;
            if (string.IsNullOrWhiteSpace(value))
                return;
            scanner.IsDetecting = false;
            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                tokenEntry.Text = value.Trim();
                await RedeemInviteAsync(value);
            });
        };
        PageContent.Add(scanner);
        AddActionLink("Cancel", async () => await LoadStudentHomeAsync());
    }
#endif

    private async Task StartAttemptAsync(Guid quizId)
    {
        try
        {
            AttemptInProgress attempt;
            if (_demoMode)
                attempt = _demo.StartAttempt(quizId, (_demoUser ?? _demo.GetDemoUserForRole(Roles.Student)).Id);
            else
            {
                var started = await _api.StartAttemptAsync(quizId);
                attempt = new AttemptInProgress(
                    started.AttemptId,
                    started.QuizTitle,
                    started.StartedAtUtc,
                    started.EndsAtUtc,
                    started.Questions.Select(question => new AttemptQuestion(question.Id, question.Text, question.OptionA, question.OptionB, question.OptionC, question.OptionD, null)).ToArray());
            }
            RenderAttempt(attempt);
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message, Colors.IndianRed);
        }
    }

    private void RenderAttempt(AttemptInProgress attempt)
    {
        SetNavigationVisible(false);
        _timer?.Stop();
        _attempt = attempt;
        _answers.Clear();
        foreach (var question in attempt.Questions)
            _answers[question.Id] = question.SelectedOption;
        _questionIndex = 0;
        ShowQuestion();
        _timer = Application.Current!.Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) =>
        {
            var remaining = attempt.EndsAtUtc - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                _timer?.Stop();
                _ = SubmitAttemptAsync(true);
                return;
            }
            if (_timerLabel is not null)
                _timerLabel.Text = T($"TIME REMAINING  ·  {remaining:mm\\:ss}");
        };
        _timer.Start();
    }

    private void ShowQuestion()
    {
        if (_attempt is null)
            return;
        ClearContent();
        AddBrandHeader(_demoMode ? "DEMO · TEST IN PROGRESS" : "TEST IN PROGRESS");
        AddHero(_attempt.QuizTitle, "Your answers are saved as you go. Once submitted, they cannot be changed.");
        var remaining = _attempt.EndsAtUtc - DateTimeOffset.UtcNow;
        _timerLabel = new Label
        {
            Text = T($"TIME REMAINING  ·  {remaining:mm\\:ss}"),
            Style = (Style)Application.Current!.Resources["Eyebrow"]
        };
        PageContent.Add(_timerLabel);
        var question = _attempt.Questions[_questionIndex];
        var card = CreateCard();
        card.Add(new Label { Text = $"QUESTION  {_questionIndex + 1}  /  {_attempt.Questions.Count}", Style = (Style)Application.Current.Resources["Eyebrow"] });
        card.Add(new Label { Text = question.Text, Style = (Style)Application.Current.Resources["QuestionTitle"] });
        AddAnswerButton(card, question, "A", question.OptionA);
        AddAnswerButton(card, question, "B", question.OptionB);
        AddAnswerButton(card, question, "C", question.OptionC);
        AddAnswerButton(card, question, "D", question.OptionD);
        PageContent.Add(card);

        var navigation = new HorizontalStackLayout { Spacing = 10 };
        if (_questionIndex > 0)
        {
            var previous = SecondaryButton("Previous");
            previous.Clicked += (_, _) => { _questionIndex--; ShowQuestion(); };
            navigation.Add(previous);
        }
        if (_questionIndex < _attempt.Questions.Count - 1)
        {
            var next = PrimaryButton("Next question");
            next.Clicked += (_, _) => { _questionIndex++; ShowQuestion(); };
            navigation.Add(next);
        }
        else
        {
            var submit = PrimaryButton("Submit test");
            submit.Clicked += async (_, _) =>
                await RunButtonOperationAsync(submit, "Working…", () => SubmitAttemptAsync(false));
            navigation.Add(submit);
        }
        PageContent.Add(navigation);
        AddStatus();
    }

    private void AddAnswerButton(CardLayout card, AttemptQuestion question, string option, string text)
    {
        var selected = _answers.GetValueOrDefault(question.Id) == option;
        var button = new Button
        {
            Text = $"{option}    {text}",
            Style = (Style)Application.Current!.Resources[selected ? "SelectedAnswer" : "AnswerAction"]
        };
        button.Clicked += async (_, _) =>
        {
            _answers[question.Id] = option;
            ShowQuestion();
            if (_demoMode && _attempt is not null)
            {
                _demo.SaveAnswerDraft(_attempt.AttemptId, _answers);
                return;
            }
            await SaveAnswerDraftAsync();
        };
        card.Add(button);
    }

    private async Task SaveAnswerDraftAsync()
    {
        if (_attempt is null)
            return;
        _saveDebounce?.Cancel();
        _saveDebounce?.Dispose();
        _saveDebounce = new CancellationTokenSource();
        var token = _saveDebounce.Token;
        try
        {
            await Task.Delay(350, token);
            if (_demoMode)
                _demo.SaveAnswerDraft(_attempt.AttemptId, _answers);
            else
                await _api.SaveAnswersAsync(_attempt.AttemptId, new Dictionary<Guid, string?>(_answers), token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (Exception exception)
        {
            SetStatus($"Could not save your answer: {exception.Message}", Colors.IndianRed);
        }
    }

    private async Task SubmitAttemptAsync(bool timedOut)
    {
        if (_attempt is null)
            return;
        if (!timedOut && !await ShowConfirmDialogAsync("Submit this test?", "After submission, your answers cannot be changed.", "Submit test"))
            return;
        _saveDebounce?.Cancel();
        _timer?.Stop();
        try
        {
            if (_demoMode)
                _currentResult = _demo.SubmitAttempt(_attempt, _answers);
            else
            {
                await _api.SubmitAttemptAsync(_attempt.AttemptId, new Dictionary<Guid, string?>(_answers));
                _currentResult = await _api.GetResultAsync(_attempt.AttemptId);
            }
            await ShowResultAsync(_attempt.AttemptId);
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message, Colors.IndianRed);
            if (DateTimeOffset.UtcNow < _attempt.EndsAtUtc)
                _timer?.Start();
        }
    }

    private async Task ShowResultAsync(Guid attemptId)
    {
        try
        {
            _currentResult = _demoMode
                ? _demo.GetResult(attemptId) ?? throw new InvalidOperationException("Demo result not found.")
                : await _api.GetResultAsync(attemptId);
            _timer?.Stop();
            SetNavigationVisible(_role is not null);
            if (_role == Roles.Student)
                _activeSection = "Results";
            ClearContent();
            AddBrandHeader(_demoMode ? "DEMO · RESULT" : "TEST RESULT");
            AddHero("Test complete.", $"You answered correctly to {_currentResult.Score} out of {_currentResult.QuestionCount} questions.");
            var scoreCard = CreateCard();
            scoreCard.Add(new Label { Text = $"{_currentResult.Score} / {_currentResult.QuestionCount}", FontSize = 34, FontAttributes = FontAttributes.Bold, TextColor = (Color)Application.Current!.Resources["Primary"] });
            scoreCard.Add(new Label { Text = $"{_currentResult.QuizTitle}  ·  {_currentResult.SubmittedAtUtc.LocalDateTime:g}", Style = (Style)Application.Current.Resources["MutedText"] });
            PageContent.Add(scoreCard);
            AddSectionCaption("ANSWER REVIEW");
            foreach (var item in _currentResult.Review)
            {
                var darkTheme = Application.Current!.RequestedTheme == AppTheme.Dark;
                var card = CreateCard(item.IsCorrect
                    ? (darkTheme ? "#203A31" : "#E9F5EF")
                    : (darkTheme ? "#3A2429" : "#FFF0EF"));
                card.Add(new Label { Text = item.Question, Style = (Style)Application.Current.Resources["SectionTitle"] });
                card.Add(new Label { Text = $"Your answer  ·  {item.SelectedAnswer ?? "Not answered"}", Style = (Style)Application.Current.Resources["MutedText"] });
                if (!item.IsCorrect)
                    card.Add(new Label
                    {
                        Text = $"Correct answer  ·  {item.CorrectAnswer}",
                        TextColor = Color.FromArgb(darkTheme ? "#F2AAA5" : "#A53E36")
                    });
                PageContent.Add(card);
            }
            AddActionLink("Back to my results", async () => await NavigateToSectionAsync("Results"));
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message, Colors.IndianRed);
        }
    }

    private async Task LoadStaffHomeAsync()
    {
        SetNavigationVisible(true);
        ClearContent();
        var isTeacher = _role == Roles.Teacher;
        AddBrandHeader(_demoMode ? $"DEMO · {RoleLabel(_role)}" : RoleLabel(_role));
        var (title, subtitle) = _activeSection switch
        {
            "Tests" => ("Test library.", "Create, update and prepare assessments for students."),
            "Results" => ("Student results.", "Filter submissions, review outcomes and export records."),
            "Users" => ("Demo users.", "Explore role-based accounts in this local workspace."),
            "Analytics" => ("Performance insights.", "Review test activity and student outcomes."),
            _ when isTeacher => ("Results overview.", "Review student performance and export records."),
            _ => ("Your workspace.", "Manage assessments and review student progress.")
        };
        AddHero(title, subtitle);
        if (_demoMode)
            AddNotice("Local demo workspace · Changes are saved on this device and are not synchronized.");
        AddStatus();

        var quizzes = _demoMode
            ? _demo.AllQuizzes
            : _role is Roles.SystemAdministrator or Roles.TestAdministrator
                ? await _api.GetManageQuizzesAsync()
                : Array.Empty<QuizSummary>();
        var results = _demoMode
            ? _demo.Results.Select(result => new StaffResult(
                result.AttemptId,
                result.QuizId,
                result.StudentName,
                _demo.Users.FirstOrDefault(user => user.Name == result.StudentName)?.Email ?? "unknown@demo.invalid",
                null,
                result.StartedAtUtc, result.SubmittedAtUtc, result.Score, result.QuestionCount)).ToArray()
            : await _api.GetStaffResultsAsync();

        if (_activeSection == "Overview")
        {
            AddStats(quizzes.Count, results.Count, _demoMode && _role == Roles.SystemAdministrator ? _demo.Users.Count : null);
            if (_role is Roles.SystemAdministrator or Roles.TestAdministrator)
                AddQuickLinkCard("Tests", "Create tests, import questions and manage QR invitations.", "Manage tests");
            AddQuickLinkCard("Results", "Filter submissions and export student results.", "Review results");
            if (_role == Roles.SystemAdministrator)
                AddQuickLinkCard("Users", "Manage demo accounts and inspect each role.", "Manage users");
            return;
        }

        if (_activeSection == "Tests" && _role is (Roles.SystemAdministrator or Roles.TestAdministrator))
        {
            AddStats(quizzes.Count, results.Count, null);
            RenderCreateQuizForm();
            AddSectionCaption("MANAGE TESTS");
            if (quizzes.Count == 0)
                AddFootnote("No tests yet. Create one above.");
            foreach (var quiz in quizzes)
                RenderQuizManagementCard(quiz);
            return;
        }

        if (_activeSection == "Users" && _role == Roles.SystemAdministrator)
        {
            AddStats(quizzes.Count, results.Count, _demoMode ? _demo.Users.Count : null);
            RenderCreateUserForm();
            if (_demoMode)
            {
                AddSectionCaption("DEMO USER DIRECTORY");
                foreach (var user in _demo.Users.OrderBy(user => user.Role).ThenBy(user => user.Name))
                    PageContent.Add(new Label { Text = $"{user.Name}  ·  {user.Email}  ·  {RoleLabel(user.Role)}", Style = (Style)Application.Current!.Resources["MutedText"] });
            }
            else
                AddFootnote("The production user directory is managed by your institution administrator.");
            return;
        }

        if (_activeSection == "Analytics")
        {
            AddStats(quizzes.Count, results.Count, _demoMode && _role == Roles.SystemAdministrator ? _demo.Users.Count : null);
            var submitted = results.Where(result => result.Score is not null && result.QuestionCount > 0).ToArray();
            var average = submitted.Length == 0
                ? 0
                : (int)Math.Round(submitted.Average(result => result.Score!.Value * 100d / result.QuestionCount));
            PageContent.Add(StatCard("AVERAGE SCORE", $"{average}%"));
            PageContent.Add(new Label
            {
                Text = submitted.Length == 0
                    ? "Scores will appear here after students submit their tests."
                    : $"Based on {submitted.Length} submitted test{(submitted.Length == 1 ? string.Empty : "s")}.",
                Style = (Style)Application.Current!.Resources["MutedText"]
            });
            return;
        }

        AddSectionCaption("STUDENT RESULTS");
        RenderResultsFilter(results);
    }

    private async Task NavigateToSectionAsync(string section)
    {
        _activeSection = section;
        if (section == "Settings")
        {
            RenderSettings();
            return;
        }
        if (section == "Profile")
        {
            RenderProfile();
            return;
        }
        if (_role == Roles.Student)
        {
            await LoadStudentHomeAsync();
            return;
        }
        await LoadStaffHomeAsync();
    }

    private IReadOnlyList<(string Key, string Icon)> GetSectionsForRole() => _role switch
    {
        Roles.Student =>
        [
            ("Overview", "⌂"),
            ("Tests", "▤"),
            ("Results", "◎"),
            ("Profile", "♙"),
            ("Settings", "⚙")
        ],
        Roles.Teacher =>
        [
            ("Overview", "⌂"),
            ("Results", "◎"),
            ("Analytics", "◫"),
            ("Profile", "♙"),
            ("Settings", "⚙")
        ],
        Roles.TestAdministrator =>
        [
            ("Overview", "⌂"),
            ("Tests", "▤"),
            ("Results", "◎"),
            ("Analytics", "◫"),
            ("Profile", "♙"),
            ("Settings", "⚙")
        ],
        Roles.SystemAdministrator =>
        [
            ("Overview", "⌂"),
            ("Tests", "▤"),
            ("Results", "◎"),
            ("Users", "♙"),
            ("Analytics", "◫"),
            ("Profile", "♙"),
            ("Settings", "⚙")
        ],
        _ => []
    };

    private Button CreateNavigationButton((string Key, string Icon) section, bool compact)
    {
        var button = new Button
        {
            Text = compact ? T(section.Key) : $"{section.Icon}   {T(section.Key)}",
            HorizontalOptions = compact ? LayoutOptions.Start : LayoutOptions.Fill,
            Padding = compact ? new Thickness(14, 8) : new Thickness(14, 10),
            Style = (Style)Application.Current!.Resources[
                _activeSection == section.Key ? "SelectedNavigationAction" : "TextAction"]
        };
        button.Clicked += async (_, _) => await NavigateToSectionAsync(section.Key);
        return button;
    }

    private void RenderProfile()
    {
        SetNavigationVisible(true);
        ClearContent();
        AddBrandHeader("PROFILE");
        AddHero("Your account.", "Review the account currently open in Examiq.");
        var user = _demoUser;
        var profile = CreateCard();
        profile.Add(new Label { Text = _displayName ?? user?.Name ?? RoleLabel(_role), Style = (Style)Application.Current!.Resources["SectionTitle"] });
        if (!string.IsNullOrWhiteSpace(user?.Email))
            profile.Add(new Label { Text = user.Email, Style = (Style)Application.Current.Resources["MutedText"] });
        profile.Add(new Label { Text = RoleLabel(_role), Style = (Style)Application.Current.Resources["MutedText"] });
        profile.Add(new Label
        {
            Text = _demoMode ? "Local demo account · stored on this device" : _authProvider == "entra" ? "Institution account · Microsoft Entra ID" : "Institution account · Examiq",
            Style = (Style)Application.Current.Resources["MutedText"]
        });
        if (!_demoMode && _authProvider == "local")
        {
            var changePassword = SecondaryButton("Change password");
            changePassword.Clicked += (_, _) => RenderChangePassword();
            profile.Add(changePassword);
        }
        PageContent.Add(profile);
        AddActionLink("Back to Overview", async () => await NavigateToSectionAsync("Overview"));
    }

    private void AddStats(int quizCount, int resultCount, int? userCount)
    {
        var stats = new Grid { ColumnSpacing = 12 };
        stats.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        stats.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        if (userCount is not null)
            stats.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        stats.Add(StatCard("ACTIVE TESTS", quizCount.ToString()), 0);
        stats.Add(StatCard("SUBMISSIONS", resultCount.ToString()), 1);
        if (userCount is not null)
            stats.Add(StatCard("DEMO ACCOUNTS", userCount.Value.ToString()), 2);
        PageContent.Add(stats);
    }

    private static Border StatCard(string label, string value)
    {
        var layout = new VerticalStackLayout { Spacing = 4 };
        layout.Add(new Label { Text = label, Style = (Style)Application.Current!.Resources["Eyebrow"] });
        layout.Add(new Label { Text = value, FontSize = 24, FontAttributes = FontAttributes.Bold, TextColor = (Color)Application.Current.Resources["Primary"] });
        return CreateCard(layout);
    }

    private void RenderCreateQuizForm()
    {
        AddSectionCaption("CREATE TEST");
        var card = CreateCard();
        var title = new Entry { Placeholder = "Test title" };
        var duration = new Entry { Placeholder = "Duration in minutes", Keyboard = Keyboard.Numeric, Text = "30" };
        var maxAttempts = new Entry { Placeholder = "Maximum attempts", Keyboard = Keyboard.Numeric, Text = "1" };
        var requiresInvite = new Switch { IsToggled = true, HorizontalOptions = LayoutOptions.End };
        card.Add(Field("Title", title));
        card.Add(Field("Time limit", duration));
        card.Add(Field("Attempts per student", maxAttempts));
        card.Add(SwitchRow("Require one-time QR invitation", requiresInvite));
        var create = PrimaryButton("Create test");
        create.Clicked += async (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(title.Text) ||
                !int.TryParse(duration.Text, out var durationMinutes) || durationMinutes is < 1 or > 600 ||
                !int.TryParse(maxAttempts.Text, out var allowedAttempts) || allowedAttempts is < 1 or > 100)
            {
                SetStatus("Enter a title, duration from 1–600 minutes and 1–100 allowed attempts.", Colors.IndianRed);
                return;
            }
            var originalText = create.Text;
            create.IsEnabled = false;
            create.Text = T("Saving…");
            try
            {
                if (_demoMode)
                    _demo.CreateQuiz(title.Text, durationMinutes, allowedAttempts, requiresInvite.IsToggled);
                else
                    await _api.CreateQuizAsync(title.Text, durationMinutes, allowedAttempts, requiresInvite.IsToggled);
                await LoadStaffHomeAsync();
                SetStatus("Test created. Import an Excel question sheet to add its questions.", Color.FromArgb("#15734B"));
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, Colors.IndianRed);
            }
            finally
            {
                create.Text = originalText;
                create.IsEnabled = true;
            }
        };
        card.Add(create);
        PageContent.Add(card);
    }

    private void RenderQuizManagementCard(QuizSummary quiz)
    {
        var card = CreateCard();
        card.Add(new Label { Text = quiz.Title, Style = (Style)Application.Current!.Resources["SectionTitle"] });
        card.Add(new Label { Text = $"{quiz.QuestionCount} questions", Style = (Style)Application.Current.Resources["MutedText"] });
        var title = new Entry { Text = quiz.Title, Placeholder = "Test title" };
        var duration = new Entry { Text = quiz.DurationMinutes.ToString(), Placeholder = "Minutes", Keyboard = Keyboard.Numeric };
        var maxAttempts = new Entry { Text = quiz.MaxAttempts.ToString(), Placeholder = "Attempts", Keyboard = Keyboard.Numeric };
        var requiresInvite = new Switch { IsToggled = quiz.RequiresInvitation, HorizontalOptions = LayoutOptions.End };
        card.Add(Field("Title", title));
        card.Add(Field("Time limit", duration));
        card.Add(Field("Maximum attempts", maxAttempts));
        card.Add(SwitchRow("Require QR invitation", requiresInvite));
        var save = SecondaryButton("Save test settings");
        save.Clicked += async (_, _) =>
        {
            if (!int.TryParse(duration.Text, out var durationMinutes) ||
                !int.TryParse(maxAttempts.Text, out var allowedAttempts))
            {
                SetStatus("Enter valid duration and attempt limits.", Colors.IndianRed);
                return;
            }
            var originalText = save.Text;
            save.IsEnabled = false;
            save.Text = T("Saving…");
            try
            {
                if (_demoMode)
                    _demo.UpdateQuiz(quiz.Id, title.Text ?? string.Empty, durationMinutes, allowedAttempts, requiresInvite.IsToggled);
                else
                    await _api.UpdateQuizAsync(quiz.Id, title.Text ?? string.Empty, durationMinutes, allowedAttempts, requiresInvite.IsToggled);
                SetStatus("Test settings saved.", Color.FromArgb("#15734B"));
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, Colors.IndianRed);
            }
            finally
            {
                save.Text = originalText;
                save.IsEnabled = true;
            }
        };
        card.Add(save);
        var tools = new HorizontalStackLayout { Spacing = 8 };
        var import = SecondaryButton("Import Excel");
        import.HorizontalOptions = LayoutOptions.Fill;
        import.Clicked += async (_, _) =>
            await RunButtonOperationAsync(import, "Working…", () => ImportQuestionsAsync(quiz.Id));
        tools.Add(import);
        var invite = SecondaryButton("Create QR");
        invite.HorizontalOptions = LayoutOptions.Fill;
        invite.Clicked += async (_, _) =>
            await RunButtonOperationAsync(invite, "Working…", () => CreateInviteAsync(quiz.Id));
        tools.Add(invite);
        card.Add(tools);
        var deactivate = new Button
        {
            Text = "Deactivate test",
            Style = (Style)Application.Current.Resources["DestructiveAction"]
        };
        deactivate.Clicked += async (_, _) =>
        {
            if (!await ShowConfirmDialogAsync("Deactivate this test?", $"“{quiz.Title}” will no longer be available to students.", "Deactivate"))
                return;
            try
            {
                if (_demoMode)
                    _demo.DeactivateQuiz(quiz.Id);
                else
                    await _api.DeactivateQuizAsync(quiz.Id);
                await LoadStaffHomeAsync();
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, Colors.IndianRed);
            }
        };
        card.Add(deactivate);
        PageContent.Add(card);
        if (_latestInvite?.QuizId == quiz.Id)
            RenderInviteCard(_latestInvite);
    }

    private async Task CreateInviteAsync(Guid quizId)
    {
        try
        {
            var minutes = await ShowPromptDialogAsync(
                "Create a QR invitation",
                "Choose how long this one-time code remains valid.",
                "60",
                "Minutes (1–1440)",
                "Create invitation");
            if (minutes is null)
                return;
            if (!int.TryParse(minutes, out var validFor) || validFor is < 1 or > 1440)
                throw new InvalidOperationException("Choose a validity period from 1 to 1440 minutes.");
            _latestInvite = _demoMode
                ? _demo.CreateInvite(quizId, validFor)
                : await _api.CreateInviteAsync(quizId, validFor);
            await LoadStaffHomeAsync();
            SetStatus("One-time QR invitation created.", Color.FromArgb("#15734B"));
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message, Colors.IndianRed);
        }
    }

    private void RenderInviteCard(InviteCreated invite)
    {
        var card = CreateCard();
        card.Add(new Label { Text = "ONE-TIME QR INVITATION", Style = (Style)Application.Current!.Resources["Eyebrow"] });
        card.Add(new Label { Text = invite.QuizTitle, Style = (Style)Application.Current.Resources["SectionTitle"] });
        card.Add(new Image
        {
            Source = QrCodeImageGenerator.CreateImage(invite.Token),
            HeightRequest = 220,
            WidthRequest = 220,
            HorizontalOptions = LayoutOptions.Center
        });
        card.Add(new Label { Text = $"Expires {invite.ExpiresAtUtc.LocalDateTime:g}  ·  Can be redeemed once", Style = (Style)Application.Current.Resources["MutedText"] });
        var token = new Entry { Text = invite.Token, IsReadOnly = true, AutomationId = "issued-invite-token" };
        card.Add(token);
        var copy = SecondaryButton("Copy invitation code");
        copy.Clicked += async (_, _) =>
        {
            await Clipboard.Default.SetTextAsync(invite.Token);
            SetStatus("Invitation code copied.", Color.FromArgb("#15734B"));
        };
        card.Add(copy);
        PageContent.Add(card);
    }

    private void RenderResultsFilter(IReadOnlyList<StaffResult> results)
    {
        var search = new Entry { Placeholder = _demoMode ? "Filter by student, email or test" : "Filter by student or email", ClearButtonVisibility = ClearButtonVisibility.WhileEditing };
        PageContent.Add(search);
        var list = new VerticalStackLayout { Spacing = 10 };
        PageContent.Add(list);
        void Refresh()
        {
            list.Clear();
            var filter = search.Text?.Trim() ?? string.Empty;
            var quizzes = _demoMode ? _demo.AllQuizzes : Array.Empty<QuizSummary>();
            var filtered = results.Where(result =>
            {
                var quizTitle = quizzes.FirstOrDefault(quiz => quiz.Id == result.QuizId)?.Title ?? string.Empty;
                return filter.Length == 0 ||
                    result.StudentName.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                    result.Email.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                    quizTitle.Contains(filter, StringComparison.OrdinalIgnoreCase);
            }).OrderByDescending(result => result.SubmittedAtUtc).ToArray();
            if (filtered.Length == 0)
            {
                list.Add(new Label { Text = "No matching submissions.", Style = (Style)Application.Current!.Resources["MutedText"] });
                return;
            }
            foreach (var result in filtered)
            {
                var card = CreateCard();
                card.Add(new Label { Text = result.StudentName, Style = (Style)Application.Current!.Resources["SectionTitle"] });
                card.Add(new Label
                {
                    Text = $"{result.Email}  ·  {result.Score?.ToString() ?? "—"} / {result.QuestionCount}  ·  {result.SubmittedAtUtc?.LocalDateTime.ToString("g") ?? "In progress"}",
                    Style = (Style)Application.Current.Resources["MutedText"]
                });
                list.Add(card);
            }
        }
        search.TextChanged += (_, _) => Refresh();
        Refresh();
        if (_demoMode)
        {
            var csv = SecondaryButton("Export CSV");
            csv.Clicked += async (_, _) =>
                await RunButtonOperationAsync(csv, "Working…", () => ExportDemoResultsAsync(false, results));
            PageContent.Add(csv);
            var excel = SecondaryButton("Export Excel");
            excel.Clicked += async (_, _) =>
                await RunButtonOperationAsync(excel, "Working…", () => ExportDemoResultsAsync(true, results));
            PageContent.Add(excel);
        }
        else
        {
            AddExportButton("Export CSV", _api.ExportResultsCsvAsync);
            AddExportButton("Export Excel", _api.ExportResultsXlsxAsync);
        }
    }

    private async Task ExportDemoResultsAsync(bool excel, IReadOnlyList<StaffResult> results)
    {
        try
        {
            var path = Path.Combine(FileSystem.CacheDirectory, excel ? "demo-results.xlsx" : "demo-results.csv");
            if (excel)
            {
                using var workbook = new XLWorkbook();
                var sheet = workbook.Worksheets.Add("Results");
                var headers = new[] { "Student", "Email", "Test ID", "Score", "Questions", "Started at", "Submitted at" }
                    .Select(T)
                    .ToArray();
                for (var index = 0; index < headers.Length; index++)
                    sheet.Cell(1, index + 1).Value = headers[index];
                for (var row = 0; row < results.Count; row++)
                {
                    var result = results[row];
                    sheet.Cell(row + 2, 1).Value = result.StudentName;
                    sheet.Cell(row + 2, 2).Value = result.Email;
                    sheet.Cell(row + 2, 3).Value = result.QuizId.ToString();
                    sheet.Cell(row + 2, 4).Value = result.Score;
                    sheet.Cell(row + 2, 5).Value = result.QuestionCount;
                    sheet.Cell(row + 2, 6).Value = result.StartedAtUtc.ToString("O");
                    sheet.Cell(row + 2, 7).Value = result.SubmittedAtUtc?.ToString("O");
                }
                workbook.SaveAs(path);
            }
            else
            {
                var builder = new StringBuilder(string.Join(',', new[]
                {
                    "Student", "Email", "Test ID", "Score", "Questions", "Started at", "Submitted at"
                }.Select(T)) + "\r\n");
                foreach (var result in results)
                    builder.AppendLine(string.Join(',', new[]
                    {
                        Csv(result.StudentName), Csv(result.Email), Csv(result.QuizId.ToString()),
                        Csv(result.Score?.ToString() ?? string.Empty), Csv(result.QuestionCount.ToString()),
                        Csv(result.StartedAtUtc.ToString("O")), Csv(result.SubmittedAtUtc?.ToString("O") ?? string.Empty)
                    }));
                await File.WriteAllTextAsync(path, builder.ToString(), Encoding.UTF8);
            }
            await Share.Default.RequestAsync(new ShareFileRequest(T("Demo results"), new ShareFile(path)));
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message, Colors.IndianRed);
        }
    }

    private void RenderCreateUserForm()
    {
        AddSectionCaption("CREATE ACCOUNT");
        var card = CreateCard();
        var name = new Entry { Placeholder = "Full name" };
        var email = new Entry { Placeholder = "name@institution.edu", Keyboard = Keyboard.Email };
        var studentId = new Entry { Placeholder = "Student ID (optional)" };
        var password = new Entry { Placeholder = "Temporary password (12+ characters)", IsPassword = true };
        var confirmPassword = new Entry { Placeholder = "Confirm temporary password", IsPassword = true };
        var roleOptions = new[]
        {
            Roles.Student, Roles.Teacher, Roles.TestAdministrator, Roles.SystemAdministrator
        }.Select(value => new RoleOption(value, RoleLabel(value))).ToArray();
        var role = new Picker
        {
            Title = T("Choose role"),
            ItemsSource = roleOptions,
            ItemDisplayBinding = new Binding(nameof(RoleOption.Label))
        };
        card.Add(Field("Name", name));
        card.Add(Field("Email", email));
        card.Add(Field("Student ID", studentId));
        card.Add(Field(_demoMode ? "Demo password" : "Temporary password", password));
        card.Add(Field("Confirm password", confirmPassword));
        if (_demoMode)
            card.Add(new Label { Text = "Demo passwords are hashed and saved only in the local app database.", Style = (Style)Application.Current!.Resources["MutedText"] });
        card.Add(role);
        var create = PrimaryButton("Create account");
        create.Clicked += async (_, _) =>
        {
            var originalText = create.Text;
            create.IsEnabled = false;
            create.Text = T("Saving…");
            try
            {
                if (role.SelectedItem is not RoleOption selectedRole)
                    throw new InvalidOperationException("Choose an account role.");
                if (!string.Equals(password.Text, confirmPassword.Text, StringComparison.Ordinal))
                    throw new InvalidOperationException("The passwords do not match.");
                if (_demoMode)
                    _demo.AddUser(name.Text ?? string.Empty, email.Text ?? string.Empty, selectedRole.Value, password.Text ?? string.Empty);
                else
                    await _api.CreateUserAsync(email.Text ?? string.Empty, name.Text ?? string.Empty, studentId.Text, password.Text ?? string.Empty, selectedRole.Value);
                await LoadStaffHomeAsync();
                SetStatus("Account created.", Color.FromArgb("#15734B"));
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, Colors.IndianRed);
            }
            finally
            {
                create.Text = originalText;
                create.IsEnabled = true;
            }
        };
        card.Add(create);
        PageContent.Add(card);
    }

    private async Task ImportQuestionsAsync(Guid quizId)
    {
        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Select a test workbook (.xlsx)",
                FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                {
                    [DevicePlatform.WinUI] = [".xlsx"],
                    [DevicePlatform.Android] = ["application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"]
                })
            });
            if (file is null)
                return;
            if (_demoMode)
            {
                await using var stream = await file.OpenReadAsync();
                _demo.ImportQuestions(quizId, stream);
            }
            else
                await _api.ImportQuizAsync(quizId, file);
            await LoadStaffHomeAsync();
            SetStatus("Questions imported successfully.", Color.FromArgb("#15734B"));
        }
        catch (Exception exception)
        {
            SetStatus(exception.Message, Colors.IndianRed);
        }
    }

    private void AddExportButton(string title, Func<Task<string>> export)
    {
        var button = SecondaryButton(title);
        button.Clicked += async (_, _) =>
            await RunButtonOperationAsync(button, "Working…", async () =>
            {
                try
                {
                    var file = await export();
                    await Share.Default.RequestAsync(new ShareFileRequest(T(title), new ShareFile(file)));
                }
                catch (Exception exception)
                {
                    SetStatus(exception.Message, Colors.IndianRed);
                }
            });
        PageContent.Add(button);
    }

    private void AddBrandHeader(string? context = null)
    {
        var header = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, Margin = new Thickness(0, 0, 0, 12) };
        var brand = new HorizontalStackLayout { Spacing = 10, VerticalOptions = LayoutOptions.Center };
        brand.Add(new Border
        {
            WidthRequest = 38,
            HeightRequest = 38,
            StrokeThickness = 0,
            BackgroundColor = (Color)Application.Current!.Resources["Primary"],
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = new Label { Text = "e", TextColor = Colors.White, FontSize = 25, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center }
        });
        brand.Add(new Label { Text = "EXAMIQ", Style = (Style)Application.Current.Resources["BrandTitle"], VerticalTextAlignment = TextAlignment.Center });
        header.Add(brand, 0);
        if (!string.IsNullOrWhiteSpace(context))
        {
            var badge = new Label { Text = context, Style = (Style)Application.Current.Resources["Eyebrow"], VerticalTextAlignment = TextAlignment.Center };
            header.Add(badge, 1);
        }
        PageContent.Add(header);
    }

    private void AddHero(string title, string subtitle)
    {
        PageContent.Add(new Label { Text = title, Style = (Style)Application.Current!.Resources["HeroTitle"] });
        PageContent.Add(new Label { Text = subtitle, Style = (Style)Application.Current.Resources["HeroSubtitle"] });
    }

    private void AddSectionCaption(string title) =>
        PageContent.Add(new Label { Text = title, Style = (Style)Application.Current!.Resources["Eyebrow"], Margin = new Thickness(0, 12, 0, 0) });

    private void AddFootnote(string text) =>
        PageContent.Add(new Label { Text = text, Style = (Style)Application.Current!.Resources["MutedText"] });

    private void AddNotice(string text)
    {
        if (!Preferences.Default.Get("show-optional-notices", true))
            return;
        PageContent.Add(new Border
        {
            BackgroundColor = Application.Current!.RequestedTheme == AppTheme.Dark
                ? Color.FromArgb("#332F24")
                : Color.FromArgb("#FFF5E7"),
            Stroke = Application.Current.RequestedTheme == AppTheme.Dark
                ? Color.FromArgb("#685431")
                : Color.FromArgb("#F5DFC1"),
            StrokeThickness = 1,
            Padding = new Thickness(14, 12),
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 14 },
            Content = new Label
            {
                Text = text,
                TextColor = Application.Current.RequestedTheme == AppTheme.Dark
                    ? Color.FromArgb("#F1D89A")
                    : Color.FromArgb("#78531D"),
                FontSize = 13
            }
        });
    }

    private static CardLayout CreateCard() => new();

    private static CardLayout CreateCard(string backgroundColor) => new(Color.FromArgb(backgroundColor));

    private static CardLayout CreateCard(View content)
    {
        var card = CreateCard();
        card.Add(content);
        return card;
    }

    private static View Field(string label, View input)
    {
        var layout = new VerticalStackLayout { Spacing = 5 };
        layout.Add(new Label { Text = label, Style = (Style)Application.Current!.Resources["FieldLabel"] });
        layout.Add(input);
        return layout;
    }

    private static View SwitchRow(string label, Switch toggle)
    {
        var row = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        row.Add(new Label { Text = label, VerticalTextAlignment = TextAlignment.Center, TextColor = (Color)Application.Current!.Resources["Primary"] }, 0);
        row.Add(toggle, 1);
        return row;
    }

    private static Button PrimaryButton(string text) => new() { Text = text, Style = (Style)Application.Current!.Resources["PrimaryAction"] };
    private static Button SecondaryButton(string text) => new() { Text = text, Style = (Style)Application.Current!.Resources["SecondaryAction"] };

    private async Task RunButtonOperationAsync(Button button, string loadingText, Func<Task> operation)
    {
        if (!button.IsEnabled)
            return;
        var originalText = button.Text;
        button.IsEnabled = false;
        button.Text = T(loadingText);
        try
        {
            await operation();
        }
        finally
        {
            button.Text = originalText;
            button.IsEnabled = true;
        }
    }

    private void AddActionLink(string text, Action action)
    {
        var button = new Button { Text = text, Style = (Style)Application.Current!.Resources["TextAction"] };
        button.Clicked += (_, _) => action();
        PageContent.Add(button);
    }

    private void AddActionLink(string text, Func<Task> action)
    {
        var button = new Button { Text = text, Style = (Style)Application.Current!.Resources["TextAction"] };
        button.Clicked += async (_, _) => await action();
        PageContent.Add(button);
    }

    private void AddStatus()
    {
        _statusLabel = new Label { IsVisible = false, LineBreakMode = LineBreakMode.WordWrap, Padding = new Thickness(12, 10) };
        _statusBanner = new Border
        {
            IsVisible = false,
            Padding = 0,
            StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 12 },
            Content = _statusLabel
        };
        PageContent.Add(_statusBanner);
    }

    private void SetStatus(string text, Color color)
    {
        if (_statusLabel is null)
            AddStatus();
        _statusLabel!.Text = T(text);
        _statusLabel.TextColor = color;
        _statusLabel.IsVisible = true;
        _statusBanner!.BackgroundColor = color == Colors.IndianRed
            ? Color.FromArgb(Application.Current!.RequestedTheme == AppTheme.Dark ? "#3A2429" : "#FFF0EF")
            : Color.FromArgb(Application.Current!.RequestedTheme == AppTheme.Dark ? "#203A31" : "#E8F5EE");
        _statusBanner.IsVisible = true;
    }

    private Task<bool> ShowConfirmDialogAsync(string title, string message, string confirmText)
    {
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        ModalContent.Children.Clear();
        ModalCard.WidthRequest = 420;
        ModalContent.Add(new Label { Text = title, Style = (Style)Application.Current!.Resources["SectionTitle"] });
        ModalContent.Add(new Label { Text = message, Style = (Style)Application.Current.Resources["MutedText"] });
        var actions = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 10 };
        var cancel = SecondaryButton("Cancel");
        cancel.Clicked += (_, _) =>
        {
            CloseModal();
            completion.TrySetResult(false);
        };
        var confirm = PrimaryButton(confirmText);
        confirm.Clicked += (_, _) =>
        {
            CloseModal();
            completion.TrySetResult(true);
        };
        actions.Add(cancel, 0);
        actions.Add(confirm, 1);
        ModalContent.Add(actions);
        ShowModal();
        return completion.Task;
    }

    private Task<string?> ShowPromptDialogAsync(string title, string message, string initialValue, string placeholder, string confirmText)
    {
        var completion = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        ModalContent.Children.Clear();
        ModalCard.WidthRequest = 420;
        ModalContent.Add(new Label { Text = title, Style = (Style)Application.Current!.Resources["SectionTitle"] });
        ModalContent.Add(new Label { Text = message, Style = (Style)Application.Current.Resources["MutedText"] });
        var input = new Entry
        {
            Text = initialValue,
            Placeholder = placeholder,
            Keyboard = Keyboard.Numeric,
            MaxLength = 4,
            ReturnType = ReturnType.Done
        };
        ModalContent.Add(input);
        var actions = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 10 };
        var cancel = SecondaryButton("Cancel");
        cancel.Clicked += (_, _) =>
        {
            CloseModal();
            completion.TrySetResult(null);
        };
        var confirm = PrimaryButton(confirmText);
        confirm.Clicked += (_, _) =>
        {
            CloseModal();
            completion.TrySetResult(input.Text);
        };
        actions.Add(cancel, 0);
        actions.Add(confirm, 1);
        ModalContent.Add(actions);
        ShowModal();
        MainThread.BeginInvokeOnMainThread(() => input.Focus());
        return completion.Task;
    }

    private Task ShowInfoDialogAsync(string title, string message, string buttonText)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ModalContent.Children.Clear();
        ModalCard.WidthRequest = 520;
        ModalContent.Add(new Label { Text = title, Style = (Style)Application.Current!.Resources["SectionTitle"] });
        ModalContent.Add(new Label { Text = message, LineBreakMode = LineBreakMode.WordWrap, Style = (Style)Application.Current.Resources["MutedText"] });
        var close = PrimaryButton(buttonText);
        close.Clicked += (_, _) =>
        {
            CloseModal();
            completion.TrySetResult();
        };
        ModalContent.Add(close);
        ShowModal();
        return completion.Task;
    }

    private void ShowModal()
    {
        ModalOverlay.Opacity = 0;
        ModalCard.Scale = 0.96;
        ModalOverlay.IsVisible = true;
        _ = ModalOverlay.FadeToAsync(1, 150, Easing.CubicOut);
        _ = ModalCard.ScaleToAsync(1, 150, Easing.CubicOut);
    }

    private void CloseModal()
    {
        ModalOverlay.IsVisible = false;
        ModalContent.Children.Clear();
    }

    private async Task NavigateHomeAsync()
    {
        _activeSection = "Overview";
        if (_demoMode)
        {
            if (_role == Roles.Student && _demoUser is not null)
            {
                var activeAttempt = _demo.GetActiveAttempt(_demoUser.Id);
                if (activeAttempt is not null)
                {
                    RenderAttempt(activeAttempt);
                    return;
                }
                await LoadStudentHomeAsync();
                return;
            }
            await LoadStaffHomeAsync();
            return;
        }
        await LoadHomeAsync();
    }

    private void SignOut()
    {
        var wasDemo = _demoMode;
        _timer?.Stop();
        _demoMode = false;
        _api.SetAccessToken(null);
        SecureStorage.Default.Remove("access-token");
        SecureStorage.Default.Remove("user-role");
        SecureStorage.Default.Remove("auth-provider");
        SecureStorage.Default.Remove("user-name");
        _role = null;
        _displayName = null;
        _authProvider = null;
        _demoUser = null;
        _activeSection = "Overview";
        if (wasDemo)
            RenderWelcome();
        else if (_api.HasBaseAddress)
            RenderLogin();
        else
            RenderWelcome();
    }

    private void SetNavigationVisible(bool visible)
    {
        _navigationVisible = visible && _role is not null;
        DesktopNavigation.Children.Clear();
        MobileNavigation.Children.Clear();
        SidebarAccountLabel.Text = _demoMode
            ? $"{_demoUser?.Name ?? "Demo account"} · {T("Local demo")}"
            : _role is null ? string.Empty : $"{RoleLabel(_role)} · {T("Institution")}";
        SidebarSignOutButton.Text = _demoMode ? T("Exit demo") : T("Sign out");
        if (_navigationVisible)
        {
            DesktopNavigation.Add(new Label
            {
                Text = T("WORKSPACE"),
                Style = (Style)Application.Current!.Resources["Eyebrow"],
                Margin = new Thickness(8, 0, 0, 4)
            });
            foreach (var section in GetSectionsForRole())
            {
                DesktopNavigation.Add(CreateNavigationButton(section, false));
                MobileNavigation.Add(CreateNavigationButton(section, true));
            }
            var mobileSignOut = SecondaryButton(_demoMode ? T("Exit demo") : T("Sign out"));
            mobileSignOut.Clicked += (_, _) => SignOut();
            MobileNavigation.Add(mobileSignOut);
        }
        OnSizeAllocated(Width, Height);
    }

    private void RenderSettings()
    {
        SetNavigationVisible(_role is not null);
        ClearContent();
        AddBrandHeader("APP SETTINGS");
        AddHero("Make Examiq yours.", "Adjust how Examiq looks and how it stores local preferences.");

        var themeCard = CreateCard();
        themeCard.Add(new Label { Text = "Appearance", Style = (Style)Application.Current!.Resources["SectionTitle"] });
        themeCard.Add(new Label
        {
            Text = "Examiq uses the theme selected here and does not follow the Windows or Android system theme.",
            Style = (Style)Application.Current.Resources["MutedText"]
        });
        var theme = Preferences.Default.Get("appearance-theme", "Light");
        var light = new Button
        {
            Text = theme == "Light" ? "Light theme  ·  Selected" : "Light theme",
            Style = (Style)Application.Current.Resources[theme == "Light" ? "PrimaryAction" : "SecondaryAction"]
        };
        light.Clicked += (_, _) =>
        {
            SetTheme("Light");
            RenderSettings();
        };
        var dark = new Button
        {
            Text = theme == "Dark" ? "Dark theme  ·  Selected" : "Dark theme",
            Style = (Style)Application.Current.Resources[theme == "Dark" ? "PrimaryAction" : "SecondaryAction"]
        };
        dark.Clicked += (_, _) =>
        {
            SetTheme("Dark");
            RenderSettings();
        };
        themeCard.Add(light);
        themeCard.Add(dark);
        PageContent.Add(themeCard);

        AddSectionCaption("LANGUAGE");
        var languageCard = CreateCard();
        languageCard.Add(new Label { Text = "App language", Style = (Style)Application.Current!.Resources["SectionTitle"] });
        var languages = new HorizontalStackLayout { Spacing = 8 };
        foreach (var language in ExamiqLocalization.SupportedLanguages)
        {
            var button = new Button
            {
                Text = ExamiqLocalization.LanguageLabel(language),
                Style = (Style)Application.Current.Resources[
                    ExamiqLocalization.CurrentLanguage == language ? "PrimaryAction" : "SecondaryAction"]
            };
            button.Clicked += (_, _) =>
            {
                ExamiqLocalization.SetLanguage(language);
                RenderSettings();
            };
            languages.Add(button);
        }
        languageCard.Add(languages);
        PageContent.Add(languageCard);

        AddSectionCaption("NOTIFICATIONS");
        var notificationCard = CreateCard();
        var tips = new Switch
        {
            IsToggled = Preferences.Default.Get("show-optional-notices", true),
            HorizontalOptions = LayoutOptions.End
        };
        tips.Toggled += (_, args) => Preferences.Default.Set("show-optional-notices", args.Value);
        notificationCard.Add(SwitchRow("Show optional tips and demo notices", tips));
        notificationCard.Add(new Label
        {
            Text = "Important errors, security messages and test status are always shown.",
            Style = (Style)Application.Current.Resources["MutedText"]
        });
        PageContent.Add(notificationCard);

        AddSectionCaption("ACCOUNT");
        var accountCard = CreateCard();
        accountCard.Add(new Label { Text = _displayName ?? _demoUser?.Name ?? RoleLabel(_role), Style = (Style)Application.Current!.Resources["SectionTitle"] });
        accountCard.Add(new Label { Text = $"{RoleLabel(_role)} · {(_demoMode ? T("Local demo") : _authProvider == "entra" ? "Microsoft Entra ID" : T("Institution account"))}", Style = (Style)Application.Current.Resources["MutedText"] });
        if (_demoMode)
        {
            accountCard.Add(new Label
            {
                Text = "This demo account does not authenticate with or synchronize to an institution.",
                Style = (Style)Application.Current.Resources["MutedText"]
            });
            var switchRole = SecondaryButton("Switch demo account");
            switchRole.Clicked += (_, _) => RenderDemoRolePicker();
            accountCard.Add(switchRole);
        }
        else if (_authProvider == "local")
        {
            var changePassword = SecondaryButton("Change password");
            changePassword.Clicked += (_, _) => RenderChangePassword();
            accountCard.Add(changePassword);
        }
        PageContent.Add(accountCard);

        AddSectionCaption("PRIVACY");
        var privacyCard = CreateCard();
        privacyCard.Add(new Label
        {
            Text = _demoMode
                ? "Demo users, tests and results are stored in this app's local database on this device. They are not uploaded or synchronized."
                : "Your institution manages production account data and test results. Contact its administrator for data access or deletion requests.",
            Style = (Style)Application.Current!.Resources["MutedText"]
        });
        PageContent.Add(privacyCard);

        AddSectionCaption("APPLICATION");
        var infoCard = CreateCard();
        infoCard.Add(new Label { Text = "Examiq", Style = (Style)Application.Current!.Resources["SectionTitle"] });
        infoCard.Add(new Label { Text = $"Version {AppInfo.Current.VersionString}", Style = (Style)Application.Current.Resources["MutedText"] });
        PageContent.Add(infoCard);

        if (_demoMode && _role == Roles.SystemAdministrator)
        {
            AddSectionCaption("LOCAL DEMO DATA");
            var dataCard = CreateCard();
            dataCard.Add(new Label { Text = "Reset demonstration workspace", Style = (Style)Application.Current.Resources["SectionTitle"] });
            dataCard.Add(new Label
            {
                Text = "Replace locally saved demo users, tests, invitations and results with the original sample data.",
                Style = (Style)Application.Current.Resources["MutedText"]
            });
            var reset = new Button { Text = "Reset demo data", Style = (Style)Application.Current.Resources["DestructiveAction"] };
            reset.Clicked += async (_, _) =>
            {
                if (!await ShowConfirmDialogAsync("Reset demo data?", "This permanently removes local demo changes and restores the original sample workspace.", "Reset data"))
                    return;
                try
                {
                    _demo.Reset();
                    _demoUser = _demo.GetDemoUserForRole(Roles.SystemAdministrator);
                    _role = Roles.SystemAdministrator;
                    RenderSettings();
                    SetStatus("Demo workspace restored to its original sample data.", Color.FromArgb("#15734B"));
                }
                catch (Exception exception)
                {
                    SetStatus($"Demo data could not be reset: {exception.Message}", Colors.IndianRed);
                }
            };
            dataCard.Add(reset);
            PageContent.Add(dataCard);
        }

        if (_role is null)
            AddActionLink("Back to welcome", RenderWelcome);
        else
            AddActionLink("Back to Overview", async () => await NavigateToSectionAsync("Overview"));
    }

    private void SetTheme(string theme)
    {
        Preferences.Default.Set("appearance-theme", theme);
        Application.Current!.UserAppTheme = theme == "Dark" ? AppTheme.Dark : AppTheme.Light;
    }

    private static void ApplySavedTheme()
    {
        var theme = Preferences.Default.Get("appearance-theme", "Light");
        Application.Current!.UserAppTheme = theme == "Dark" ? AppTheme.Dark : AppTheme.Light;
    }

    private void RenderChangePassword()
    {
        _activeSection = "Profile";
        SetNavigationVisible(true);
        ClearContent();
        AddBrandHeader("ACCOUNT SECURITY");
        AddHero("Change password.", "Use at least 12 characters with uppercase, lowercase, a number and a symbol.");
        var card = CreateCard();
        var current = new Entry { Placeholder = "Current password", IsPassword = true };
        var next = new Entry { Placeholder = "New password", IsPassword = true };
        var confirm = new Entry { Placeholder = "Confirm new password", IsPassword = true };
        card.Add(Field("Current password", current));
        card.Add(Field("New password", next));
        card.Add(Field("Confirm new password", confirm));
        AddStatus();
        var update = PrimaryButton("Update password");
        update.Clicked += async (_, _) =>
        {
            if (!string.Equals(next.Text, confirm.Text, StringComparison.Ordinal))
            {
                SetStatus("The new passwords do not match.", Colors.IndianRed);
                return;
            }
            if (!IsValidPassword(next.Text ?? string.Empty))
            {
                SetStatus("Use at least 12 characters with uppercase, lowercase, a number and a symbol.", Colors.IndianRed);
                return;
            }
            try
            {
                await _api.ChangePasswordAsync(current.Text ?? string.Empty, next.Text ?? string.Empty);
                SetStatus("Password updated successfully.", Color.FromArgb("#15734B"));
            }
            catch (Exception exception)
            {
                SetStatus(exception.Message, Colors.IndianRed);
            }
        };
        card.Add(update);
        PageContent.Add(card);
        AddActionLink("Back to Profile", async () => await NavigateToSectionAsync("Profile"));
    }

    private static bool IsValidPassword(string password) =>
        Encoding.UTF8.GetByteCount(password) <= 72 &&
        password.Length >= 12 &&
        password.Any(char.IsUpper) &&
        password.Any(char.IsLower) &&
        password.Any(char.IsDigit) &&
        password.Any(character => !char.IsLetterOrDigit(character));

    private static string RoleLabel(string? role) => T(role switch
    {
        Roles.SystemAdministrator => "SYSTEM ADMINISTRATOR",
        Roles.TestAdministrator => "TEST ADMINISTRATOR",
        Roles.Teacher => "TEACHER / OBSERVER",
        Roles.Student => "STUDENT",
        _ => "ACCOUNT"
    });

    private static string T(string text) => ExamiqLocalization.Translate(text);

    private void LocalizeTree(View view)
    {
        switch (view)
        {
            case Label label when label.Text is not null:
                label.Text = T(label.Text);
                break;
            case Button button:
                button.Text = T(button.Text);
                if (!_feedbackButtons.TryGetValue(button, out _))
                {
                    _feedbackButtons.Add(button, new object());
                    button.Pressed += async (_, _) => await button.ScaleToAsync(0.985, 65, Easing.CubicOut);
                    button.Released += async (_, _) => await button.ScaleToAsync(1, 100, Easing.CubicOut);
                }
                break;
            case Entry entry:
                entry.Placeholder = T(entry.Placeholder ?? string.Empty);
                break;
            case Editor editor:
                editor.Placeholder = T(editor.Placeholder ?? string.Empty);
                break;
        }

        if (view is Layout layout)
        {
            foreach (var child in layout.Children.OfType<View>())
                LocalizeTree(child);
            if (!_localizedLayouts.TryGetValue(layout, out _))
            {
                _localizedLayouts.Add(layout, new object());
                layout.ChildAdded += (_, args) =>
                {
                    if (args.Element is View added)
                        LocalizeTree(added);
                };
            }
        }
        else if (view is Border border && border.Content is View borderContent)
            LocalizeTree(borderContent);
        else if (view is ContentView contentView && contentView.Content is View content)
            LocalizeTree(content);
        else if (view is ScrollView scrollView && scrollView.Content is View scrollContent)
            LocalizeTree(scrollContent);
    }

    private static string Csv(string value) => $"\"{value.Replace("\"", "\"\"")}\"";

    private void ClearContent()
    {
        PageContent.Opacity = 0;
        _animateNextPage = true;
        PageContent.Clear();
        _statusLabel = null;
        _statusBanner = null;
        _timerLabel = null;
        _roleCardsGrid = null;
    }

    private sealed class CardLayout : Border
    {
        private readonly VerticalStackLayout _layout = new() { Padding = 20, Spacing = 12 };

        public CardLayout(Color? background = null)
        {
            var dark = Application.Current!.RequestedTheme == AppTheme.Dark;
            BackgroundColor = background ?? (dark ? Color.FromArgb("#1C2533") : Colors.White);
            Stroke = Color.FromArgb(dark ? "#344155" : "#E5EAF2");
            StrokeThickness = 1;
            Padding = 0;
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 18 };
            Content = _layout;
        }

        public void Add(View view) => _layout.Add(view);
    }

    private sealed record RoleOption(string Value, string Label);
}
