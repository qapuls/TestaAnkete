using StudentTesting.Client.Services;

namespace StudentTesting.Client;

public partial class MainPage
{
    private bool CanAuthor => _role is Roles.SystemAdministrator or Roles.TestAdministrator || (_demoMode && _role == Roles.Teacher);
    private static readonly string[] QuestionKinds = ["SingleChoice", "MultipleChoice", "TrueFalse", "ShortAnswer"];
    private static readonly string[] QuestionKindLabels = ["Single choice", "Multiple answers", "True / False", "Short answer"];
    private bool _authorDirty;

    private void OpenAssessmentStudio(Guid quizId, string tab = "Questions", Guid? selectedId = null)
    {
        if (!_demoMode) {
            ClearContent(); AddHero("Assessment settings", "Connected institution workspace"); AddStatus();
            AddNotice("The connected API currently supports Excel import and basic settings. The advanced editor is available in the local demo.");
            RenderQuizEditor(new QuizSummary(quizId, "Assessment", 30, 0, 1, true)); return;
        }
        var quiz = _demo.AllQuizzes.First(q => q.Id == quizId);
        ClearContent();
        AddBrandHeader("ASSESSMENT STUDIO  /  LOCAL DEMO");
        var heading = new Grid { ColumnDefinitions = { new(GridLength.Star), new(GridLength.Auto) }, ColumnSpacing = 16 };
        var titles = new VerticalStackLayout { Spacing = 6 };
        titles.Add(new Label { StyleId="user-content", Text=quiz.Title, FontSize = 28, FontFamily = "OpenSansSemibold" });
        titles.Add(new Label { Text = L("{0} questions · {1} min · {2} attempt(s) · Saved on this device",quiz.QuestionCount,quiz.DurationMinutes,quiz.MaxAttempts), Style = (Style)Application.Current!.Resources["MutedText"] });
        heading.Add(titles, 0);
        var back = SecondaryButton("← Library");
        back.Clicked += async (_,_) => { if (await LeaveEditorAsync()) await NavigateToSectionAsync("Tests"); };
        heading.Add(back,1); PageContent.Add(heading);
        var tabs = new HorizontalStackLayout { Spacing = 10, Margin = new Thickness(0,8,0,4) };
        foreach (var name in new[] { "Questions", "Rules & access", "Preview" }) {
            var button = name == tab ? PrimaryButton(name) : SecondaryButton(name);
            button.Clicked += async (_,_) => { if (await LeaveEditorAsync()) OpenAssessmentStudio(quizId,name); }; tabs.Add(button);
        }
        PageContent.Add(tabs); AddStatus();
        if (tab == "Rules & access") { RenderAssessmentRules(quiz); return; }
        if (tab == "Preview") { RenderAssessmentPreview(quiz); return; }
        RenderQuestionWorkspace(quiz, selectedId);
    }

    private async Task<bool> LeaveEditorAsync()
    {
        if (!_authorDirty) return true;
        if (!await ShowConfirmDialogAsync("Leave without saving?", "Your current changes have not been saved. Save the question or settings to keep them.", "Discard changes")) return false;
        _authorDirty = false; return true;
    }

    private void RenderQuestionWorkspace(QuizSummary quiz, Guid? selectedId)
    {
        var questions = _demo.GetAuthoredQuestions(quiz.Id);
        var layout = new Grid { ColumnSpacing = 20, RowSpacing = 20 };
        var wide = Width >= 1150;
        layout.ColumnDefinitions.Add(new(wide ? new GridLength(280) : GridLength.Star));
        if (wide) layout.ColumnDefinitions.Add(new(GridLength.Star));
        layout.RowDefinitions.Add(new(GridLength.Auto)); if (!wide) layout.RowDefinitions.Add(new(GridLength.Auto));
        var index = CreateCard();
        index.Add(new Label { Text = $"QUESTION BANK  /  {questions.Count}", Style = (Style)Application.Current!.Resources["Eyebrow"] });
        var add = PrimaryButton("+ Add question");
        add.Clicked += async (_,_) => { if (await LeaveEditorAsync()) OpenAssessmentStudio(quiz.Id); }; index.Add(add);
        var search = new SearchBar { Placeholder = "Find a question" };
        index.Add(search);
        var questionList = new VerticalStackLayout { Spacing = 6 }; index.Add(questionList);
        void Filter() {
            questionList.Clear();
            foreach (var (authored, position) in questions.Select((q,i)=>(q,i))) {
                if (!authored.Question.Text.Contains(search.Text ?? "", StringComparison.OrdinalIgnoreCase)) continue;
                var pick = SecondaryButton($"{position + 1:00}   {authored.Question.Text}");
                pick.LineBreakMode = LineBreakMode.TailTruncation;
                if (authored.Question.Id == selectedId) { pick.BackgroundColor = Color.FromArgb("#ECEBFF"); pick.TextColor = Color.FromArgb("#252044"); }
                pick.Clicked += async (_,_) => { if (await LeaveEditorAsync()) OpenAssessmentStudio(quiz.Id, "Questions", authored.Question.Id); };
                questionList.Add(pick);
            }
        }
        search.TextChanged += (_,_) => Filter(); Filter();
        if (questions.Count == 0) index.Add(new Label { Text = "Start with your first question, or import an Excel question sheet.", Style = (Style)Application.Current.Resources["MutedText"] });
        var import = SecondaryButton("Import Excel (.xlsx)");
        import.Clicked += async (_,_) => { if (await LeaveEditorAsync()) await ImportQuestionsAsync(quiz.Id); }; index.Add(import);
        layout.Add(index,0,0);
        var selected = questions.FirstOrDefault(q => q.Question.Id == selectedId);
        var form = BuildQuestionForm(quiz, selected);
        layout.Add(form,wide ? 1 : 0,wide ? 0 : 1);
        PageContent.Add(layout);
    }

    private CardLayout BuildQuestionForm(QuizSummary quiz, AuthoredQuestion? authored)
    {
        var card = CreateCard();
        card.Add(new Label { Text = T(authored is null ? "New question" : "Edit question"), FontSize = 22, FontFamily = "OpenSansSemibold" });
        var kind = new Picker { Title = "Choose a format", ItemsSource = QuestionKindLabels.Select(T).ToArray(), SelectedIndex = authored is null ? 0 : Array.IndexOf(QuestionKinds, authored.Question.Kind) };
        if (kind.SelectedIndex < 0) kind.SelectedIndex = 0;
        card.Add(Field("Question type",kind));
        var prompt = new Editor { Text = authored?.Question.Text, Placeholder = "What would you like to ask?", AutoSize = EditorAutoSizeOption.TextChanges, MinimumHeightRequest = 100, MaximumHeightRequest = 240 };
        card.Add(Field("Question",prompt));
        var answers = new VerticalStackLayout { Spacing = 10 }; card.Add(answers);
        var optionInputs = new List<Entry>(); var correctChecks = new List<CheckBox>();
        var optionDrafts = authored is null ? new[] { "", "", "", "" } : new[] { authored.Question.OptionA,authored.Question.OptionB,authored.Question.OptionC,authored.Question.OptionD };
        var correctDraft = authored?.CorrectAnswer.Split(',').ToHashSet() ?? [];
        var previousKind = kind.SelectedIndex;
        var accepted = new Entry { Placeholder = "Accepted answer (not case-sensitive)", Text = authored?.Question.Kind == "ShortAnswer" ? authored.CorrectAnswer : "" };
        void BuildOptions() {
            answers.Clear(); optionInputs.Clear(); correctChecks.Clear();
            if (kind.SelectedIndex == 3) {
                answers.Add(Field("Answer key",accepted));
                answers.Add(new Label { Text = "Leading and trailing spaces are ignored. Spelling must otherwise match. One point for a correct answer.", Style = (Style)Application.Current!.Resources["MutedText"] }); return;
            }
            answers.Add(new Label { Text = kind.SelectedIndex == 1 ? "Select every correct answer. Students must select the exact set." : "Select the correct answer.", Style = (Style)Application.Current!.Resources["MutedText"] });
            var original = optionDrafts;
            for (var i = 0; i < (kind.SelectedIndex == 2 ? 2 : 4); i++) {
                var option = i; var letter = ((char)('A'+i)).ToString();
                var check = new CheckBox { IsChecked = correctDraft.Contains(letter), Color = Color.FromArgb("#635BFF") };
                var input = new Entry { Text = kind.SelectedIndex == 2 ? T(i == 0 ? "True" : "False") : original[i], Placeholder = L("Answer {0}",letter), IsReadOnly = kind.SelectedIndex == 2 };
                var row = new Grid { ColumnDefinitions = { new(GridLength.Auto), new(GridLength.Star) }, ColumnSpacing = 8 };
                row.Add(check,0); row.Add(input,1); answers.Add(row); correctChecks.Add(check); optionInputs.Add(input);
                input.TextChanged += (_,_) => _authorDirty = true;
                check.CheckedChanged += (_,e) => {
                    _authorDirty = true;
                    if (e.Value && kind.SelectedIndex != 1) for (var n = 0; n < correctChecks.Count; n++) if (n != option) correctChecks[n].IsChecked = false;
                };
            }
        }
        BuildOptions();
        kind.SelectedIndexChanged += (_,_) => {
            if(previousKind is 0 or 1 && optionInputs.Count==4) optionDrafts=optionInputs.Select(e=>e.Text ?? "").ToArray();
            correctDraft.Clear(); previousKind=kind.SelectedIndex;
            _authorDirty = true; BuildOptions();
        };
        prompt.TextChanged += (_,_) => _authorDirty = true; accepted.TextChanged += (_,_) => _authorDirty = true;
        var status = new Label { Text = "Each question is worth one point. Save before switching questions.", Style = (Style)Application.Current!.Resources["MutedText"] }; card.Add(status);
        var actions = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };
        var save = PrimaryButton(authored is null ? "Add to assessment" : "Save question");
        save.Clicked += (_,_) => {
            try {
                string Option(int i) => i < optionInputs.Count ? optionInputs[i].Text?.Trim() ?? "" : "";
                var correct = kind.SelectedIndex == 3 ? accepted.Text ?? "" : string.Join(",", correctChecks.Select((c,i)=>(c,i)).Where(x=>x.c.IsChecked).Select(x=>((char)('A'+x.i)).ToString()));
                var id = authored?.Question.Id ?? Guid.NewGuid();
                _demo.SaveQuestion(quiz.Id, new(id, prompt.Text?.Trim() ?? "", Option(0), Option(1), Option(2), Option(3), QuestionKinds[kind.SelectedIndex]), correct);
                _authorDirty = false; OpenAssessmentStudio(quiz.Id,"Questions",id); SetStatus("Question saved on this device.",Color.FromArgb("#635BFF"));
            } catch(Exception ex) { status.Text = T(ex.Message); status.TextColor = Colors.IndianRed; }
        };
        actions.Add(save);
        if (authored is not null) {
            var copy = SecondaryButton("Duplicate"); copy.Clicked += async (_,_) => { if (!await LeaveEditorAsync()) return; try { var q = authored.Question with { Id = Guid.NewGuid(), Text = authored.Question.Text + " (copy)" }; _demo.SaveQuestion(quiz.Id,q,authored.CorrectAnswer); OpenAssessmentStudio(quiz.Id,"Questions",q.Id); } catch(Exception ex) { status.Text=T(ex.Message); } }; actions.Add(copy);
            foreach(var (label,direction) in new[] { ("Move up",-1), ("Move down",1) }) {
                var move = SecondaryButton(label); move.Clicked += async (_,_) => { if(await LeaveEditorAsync()) { _demo.MoveQuestion(quiz.Id,authored.Question.Id,direction); OpenAssessmentStudio(quiz.Id,"Questions",authored.Question.Id); } }; actions.Add(move);
            }
            var delete = SecondaryButton("Delete"); delete.TextColor = Colors.IndianRed;
            delete.Clicked += async (_,_) => { if (await ShowConfirmDialogAsync("Delete this question?", "Existing submitted results and active attempts keep their original question snapshot.", "Delete question")) { _demo.DeleteQuestion(quiz.Id,authored.Question.Id); _authorDirty=false; OpenAssessmentStudio(quiz.Id); } }; actions.Add(delete);
        }
        foreach(var view in actions.Children.OfType<View>()) view.Margin = new Thickness(0,0,8,8);
        card.Add(actions); return card;
    }

    private void RenderAssessmentRules(QuizSummary quiz)
    {
        var rules = _demo.GetRules(quiz.Id); var card = CreateCard();
        card.Add(new Label { Text = "Rules & access", FontSize = 22, FontFamily = "OpenSansSemibold" });
        var title = new Entry { Text=quiz.Title }; card.Add(Field("Assessment title",title));
        var instructions = new Editor { Text=rules.Instructions, AutoSize=EditorAutoSizeOption.TextChanges, MinimumHeightRequest=90 }; card.Add(Field("Instructions shown before starting",instructions));
        var limits = new Grid { ColumnDefinitions = { new(GridLength.Star),new(GridLength.Star),new(GridLength.Star) },ColumnSpacing=16 };
        var duration = new Entry { Text=quiz.DurationMinutes.ToString(), Keyboard=Keyboard.Numeric };
        var attempts = new Entry { Text=quiz.MaxAttempts.ToString(), Keyboard=Keyboard.Numeric };
        var sample = new Entry { Text=rules.QuestionLimit.ToString(), Keyboard=Keyboard.Numeric };
        limits.Add(Field("Minutes (1–600)",duration),0); limits.Add(Field("Attempts (1–100)",attempts),1); limits.Add(Field("Random sample (0 = all)",sample),2); card.Add(limits);
        var shuffleQ = new Switch { IsToggled=rules.ShuffleQuestions }; var shuffleA = new Switch { IsToggled=rules.ShuffleAnswers }; var invite = new Switch { IsToggled=quiz.RequiresInvitation };
        card.Add(SwitchRow("Shuffle question order for each attempt",shuffleQ));
        card.Add(SwitchRow("Shuffle answer options for choice questions",shuffleA));
        card.Add(SwitchRow("Require a one-time QR invitation",invite));
        card.Add(new Label { Text="Random samples and shuffled options create individual variants automatically. Every attempt keeps its own answer key, even if you edit the test later. Students can always review their submitted answers.", Style=(Style)Application.Current!.Resources["MutedText"] });
        var error = new Label { TextColor=Colors.IndianRed }; card.Add(error);
        foreach(var entry in new[] { title,duration,attempts,sample }) entry.TextChanged += (_,_) => _authorDirty=true;
        instructions.TextChanged += (_,_) => _authorDirty=true;
        foreach(var toggle in new[] { shuffleQ,shuffleA,invite }) toggle.Toggled += (_,_) => _authorDirty=true;
        var save = PrimaryButton("Save rules");
        save.Clicked += (_,_) => { try {
            if(!int.TryParse(duration.Text,out var mins) || mins is < 1 or > 600 || !int.TryParse(attempts.Text,out var max) || max is < 1 or > 100 || !int.TryParse(sample.Text,out var count) || count < 0 || count > quiz.QuestionCount || string.IsNullOrWhiteSpace(title.Text) || title.Text.Length > 200 || (instructions.Text?.Length ?? 0)>4000) throw new InvalidOperationException("Check title, duration, attempts and sample size. The sample cannot exceed the question bank.");
            _demo.UpdateQuiz(quiz.Id,title.Text,mins,max,invite.IsToggled);
            _demo.SaveRules(quiz.Id,new(instructions.Text ?? "",shuffleQ.IsToggled,shuffleA.IsToggled,count)); _authorDirty=false; OpenAssessmentStudio(quiz.Id,"Rules & access"); SetStatus("Rules saved.",Color.FromArgb("#635BFF"));
        } catch(Exception ex) { error.Text=T(ex.Message); } }; card.Add(save); PageContent.Add(card);
        var actions = new HorizontalStackLayout { Spacing=10 };
        var qr = SecondaryButton("Create QR invitation"); qr.Clicked += async (_,_) => { if(await LeaveEditorAsync()) await CreateInviteAsync(quiz.Id); }; actions.Add(qr);
        var duplicate = SecondaryButton("Duplicate assessment"); duplicate.Clicked += async (_,_) => { if(!await LeaveEditorAsync()) return; var copy=_demo.DuplicateQuiz(quiz.Id); OpenAssessmentStudio(copy.Id); }; actions.Add(duplicate);
        var archive = SecondaryButton("Deactivate"); archive.TextColor=Colors.IndianRed; archive.Clicked += async (_,_) => { if(await ShowConfirmDialogAsync("Deactivate assessment?","It will disappear from the active library. Previous results remain available.","Deactivate")) { _demo.DeactivateQuiz(quiz.Id); _authorDirty=false; await NavigateToSectionAsync("Tests"); } }; actions.Add(archive);
        PageContent.Add(actions);
    }

    private void RenderAssessmentPreview(QuizSummary quiz)
    {
        AddNotice("PREVIEW · This does not start a timed attempt or save a result. Changes must be saved before previewing.");
        AddFootnote(_demo.GetRules(quiz.Id).Instructions);
        foreach(var (authored,index) in _demo.GetAuthoredQuestions(quiz.Id).Select((q,i)=>(q,i))) {
            var card=CreateCard(); var q=authored.Question;
            card.Add(new Label { Text=L("QUESTION {0} · {1}",index+1,T(QuestionKindLabels[Math.Max(0,Array.IndexOf(QuestionKinds,q.Kind))])),Style=(Style)Application.Current!.Resources["Eyebrow"] });
            card.Add(new Label { StyleId="user-content", Text=q.Text,Style=(Style)Application.Current.Resources["QuestionTitle"] });
            if(q.Kind=="ShortAnswer") card.Add(new Entry { Placeholder="Type your answer" });
            else foreach(var option in new[] { q.OptionA,q.OptionB,q.OptionC,q.OptionD }.Where(o=>!string.IsNullOrWhiteSpace(o))) {
                var row=new HorizontalStackLayout { Spacing=12 }; row.Add(q.Kind=="MultipleChoice" ? new CheckBox() : new RadioButton { GroupName=q.Id.ToString() }); row.Add(new Label { StyleId="user-content", Text=q.Kind=="TrueFalse" ? T(option) : option,VerticalTextAlignment=TextAlignment.Center }); card.Add(row);
            }
            PageContent.Add(card);
        }
        if(quiz.QuestionCount==0) AddFootnote("Add your first question in the Questions tab to see a preview.");
    }
}
