using StudentTesting.Client.Services;

namespace StudentTesting.Client;

public partial class MainPage
{
    private void RenderResultsFilter(IReadOnlyList<StaffResult> results)
    {
        var toolbar=new Grid { ColumnDefinitions={ new(GridLength.Star),new(GridLength.Auto),new(GridLength.Auto) },ColumnSpacing=12 };
        var search=new SearchBar { Placeholder="Search student, email or assessment" }; toolbar.Add(search,0);
        var period=new Picker { Title="Period",ItemsSource=new[] { "All time","Last 7 days","Last 30 days" }.Select(T).ToArray(),SelectedIndex=0,WidthRequest=160 }; toolbar.Add(period,1);
        var sort=new Picker { Title="Sort",ItemsSource=new[] { "Newest first","Highest score","Lowest score" }.Select(T).ToArray(),SelectedIndex=0,WidthRequest=160 }; toolbar.Add(sort,2);
        PageContent.Add(toolbar);
        var tools=new HorizontalStackLayout { Spacing=10 };
        var csv=SecondaryButton("Export CSV"); var excel=SecondaryButton("Export Excel");
        tools.Add(csv);tools.Add(excel);PageContent.Add(tools);
        var count=new Label { Style=(Style)Application.Current!.Resources["MutedText"] }; PageContent.Add(count);
        var list=new VerticalStackLayout { Spacing=10 }; PageContent.Add(list);
        IReadOnlyList<StaffResult> filtered=[];
        void Refresh() {
            list.Clear(); var query=search.Text?.Trim() ?? "";
            var cutoff=period.SelectedIndex==0 ? DateTimeOffset.MinValue : DateTimeOffset.UtcNow.AddDays(period.SelectedIndex==1 ? -7 : -30);
            var rows=results.Where(r=> (r.SubmittedAtUtc ?? r.StartedAtUtc)>=cutoff &&
                (query.Length==0 || r.StudentName.Contains(query,StringComparison.OrdinalIgnoreCase) || r.Email.Contains(query,StringComparison.OrdinalIgnoreCase) || (_demoMode && (_demo.GetResult(r.Id)?.QuizTitle ?? "").Contains(query,StringComparison.OrdinalIgnoreCase))));
            double Percent(StaffResult r)=> r.QuestionCount==0 ? 0 : (r.Score ?? 0)*100d/r.QuestionCount;
            filtered=(sort.SelectedIndex switch { 1=>rows.OrderByDescending(Percent),2=>rows.OrderBy(Percent),_=>rows.OrderByDescending(r=>r.SubmittedAtUtc) }).ToArray();
            count.Text=L("{0} of {1} submissions · Exports include the filtered rows",filtered.Count,results.Count);
            csv.IsEnabled=filtered.Count>0;excel.IsEnabled=filtered.Count>0;
            foreach(var result in filtered) {
                var card=CreateCard();
                var row=new Grid { ColumnDefinitions={ new(GridLength.Star),new(GridLength.Auto),new(GridLength.Auto) },ColumnSpacing=24 };
                var identity=new VerticalStackLayout { Spacing=5 };
                identity.Add(new Label { StyleId="user-content", Text=result.StudentName,FontSize=18,FontFamily="OpenSansSemibold" });
                identity.Add(new Label { Text=result.Email,Style=(Style)Application.Current!.Resources["MutedText"] });
                identity.Add(new Label { Text=$"{(_demoMode ? _demo.GetResult(result.Id)?.QuizTitle : "Assessment")} · {result.SubmittedAtUtc?.LocalDateTime:g}",Style=(Style)Application.Current!.Resources["MutedText"] }); row.Add(identity,0);
                row.Add(new Label { Text=$"{result.Score} / {result.QuestionCount}\n{Percent(result):F0}%",FontSize=20,HorizontalTextAlignment=TextAlignment.End,VerticalTextAlignment=TextAlignment.Center },1);
                if(_demoMode) { var review=SecondaryButton("View attempt →");review.VerticalOptions=LayoutOptions.Center;review.Clicked+=async(_,_)=>await ShowResultAsync(result.Id);row.Add(review,2); }
                card.Add(row);list.Add(card);
            }
            if(filtered.Count==0) list.Add(new Label { Text="No matching results. Try another filter or complete an assessment as a student.",Margin=new Thickness(0,24),Style=(Style)Application.Current!.Resources["MutedText"] });
        }
        search.TextChanged+=(_,_)=>Refresh();period.SelectedIndexChanged+=(_,_)=>Refresh();sort.SelectedIndexChanged+=(_,_)=>Refresh();
        csv.Clicked+=async(_,_)=>await RunButtonOperationAsync(csv,"Exporting…",()=>ExportDemoResultsAsync(false,filtered));
        excel.Clicked+=async(_,_)=>await RunButtonOperationAsync(excel,"Exporting…",()=>ExportDemoResultsAsync(true,filtered));
        Refresh();
    }

    private void RenderAnswerReview(AttemptResult result)
    {
        var toggle=new Switch(); PageContent.Add(SwitchRow("Show incorrect answers only",toggle));
        var list=new VerticalStackLayout { Spacing=12 };PageContent.Add(list);
        void Refresh() {
            list.Clear();
            foreach(var (item,index) in result.Review.Select((q,i)=>(q,i))) {
                if(toggle.IsToggled && item.IsCorrect)continue;
                var card=CreateCard();
                var badge=new Label { Text=L("QUESTION {0}  /  {1}",index+1,T(item.IsCorrect ? "CORRECT" : "NEEDS REVIEW")),FontSize=11,CharacterSpacing=1 };
                badge.SetAppThemeColor(Label.TextColorProperty,item.IsCorrect ? Color.FromArgb("#635BFF") : Color.FromArgb("#A53E36"),item.IsCorrect ? Color.FromArgb("#C5BEFF") : Color.FromArgb("#F2AAA5"));card.Add(badge);
                card.Add(new Label { StyleId="user-content", Text=item.Question,FontSize=19,FontFamily="OpenSansSemibold" });
                var selectedAnswer=item.SelectedAnswer ?? T("Not answered");
                var correctAnswer=item.CorrectAnswer;
                if(item.Kind=="TrueFalse") { selectedAnswer=T(selectedAnswer); correctAnswer=T(correctAnswer); }
                card.Add(new Label { Text=L("Selected answer: {0}",selectedAnswer),Style=(Style)Application.Current!.Resources["MutedText"] });
                card.Add(new Label { Text=L("Correct answer: {0}",correctAnswer) });list.Add(card);
            }
            if(toggle.IsToggled && result.Review.All(q=>q.IsCorrect))list.Add(new Label { Text="All answers are correct. Well done!",Margin=new Thickness(0,16) });
        }
        toggle.Toggled+=(_,_)=>Refresh();Refresh();
    }
}
