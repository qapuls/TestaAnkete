using StudentTesting.Client.Services;
namespace StudentTesting.Client;
public partial class MainPage
{
    private void AddBrandHeader(string? context = null)
    {
        var header = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, Margin = new Thickness(0,0,0,8) };
        var breadcrumb = new Label { Text = _navigationVisible ? L("Workspace  /  {0}",T(_activeSection)) : T("EXAMIQ  /  ASSESSMENT STUDIO"), FontSize = 12, TextColor = Application.Current!.RequestedTheme == AppTheme.Dark ? Color.FromArgb("#A9B6C7") : Color.FromArgb("#718096"), VerticalTextAlignment = TextAlignment.Center };
        var identity = new HorizontalStackLayout { Spacing=12 };
        if(!_navigationVisible) identity.Add(new Image { Source="brandmark.png",WidthRequest=30,HeightRequest=30 });
        identity.Add(breadcrumb);header.Add(identity,0);
        if (_demoMode && _role is not null && _attempt is null) {
            var switchRole = SecondaryButton("Demo · Switch role"); switchRole.MinimumHeightRequest=36; switchRole.Padding=new Thickness(12,6);
            switchRole.Clicked += async (_,_) => { if(await LeaveEditorAsync()) RenderDemoRolePicker(); }; header.Add(switchRole,1);
        } else if (!string.IsNullOrWhiteSpace(context)) header.Add(new Label { Text=context, FontSize=11, VerticalTextAlignment=TextAlignment.Center },1);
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
        if (!Preferences.Default.Get("show-optional-notices", true)) return;
        PageContent.Add(new Label { Text = "●  " + T(text), FontSize = 12, TextColor = Application.Current!.RequestedTheme == AppTheme.Dark ? Color.FromArgb("#C5BEFF") : Color.FromArgb("#716B9A"), Margin = new Thickness(0,0,0,6) });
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
        var caption = new Label { Text = label, VerticalTextAlignment = TextAlignment.Center };
        caption.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#292B3D"), Color.FromArgb("#EFF3F9"));
        row.Add(caption, 0);
        row.Add(toggle, 1);
        return row;
    }

    private static Button PrimaryButton(string text) => new() { Text = T(text), Style = (Style)Application.Current!.Resources["PrimaryAction"] };
    private static Button SecondaryButton(string text) => new() { Text = T(text), Style = (Style)Application.Current!.Resources["SecondaryAction"] };

}
