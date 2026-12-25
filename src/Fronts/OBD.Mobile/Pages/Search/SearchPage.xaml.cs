namespace OBD.Mobile.Pages.Search;

public partial class SearchPage : ContentPage
{
    private readonly SearchViewModel _vm;
    private Window? _window;

    public SearchPage(SearchViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
        _vm = vm;

        // The page lives as long as the app: the window it is shown in may be a new one
        Loaded += (_, _) => FollowWindow();
    }

    // The app left: the sensitive notes are locked again, also under a note the search opened
    private void FollowWindow()
    {
        if (Window is not { } window || ReferenceEquals(window, _window))
            return;

        if (_window is not null)
            _window.Stopped -= OnWindowStopped;

        _window = window;
        window.Stopped += OnWindowStopped;
    }

    private void OnWindowStopped(object? sender, EventArgs e) => _vm.LockSensitive();

    // Closed, the search forgets the check; under a result it opened or under a popup, it keeps it
    private void LockWhenClosed()
    {
        if (Shell.Current?.Navigation.NavigationStack.Contains(this) is not true)
            _vm.LockSensitive();
    }

    protected override void OnNavigatedTo(NavigatedToEventArgs args)
    {
        base.OnNavigatedTo(args);
        MainSearchBar.Focus();
    }

    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        MainSearchBar.Unfocus();

        // Now, and once the navigation is over: the page may still be on the stack while it is being closed
        LockWhenClosed();
        Dispatcher.Dispatch(LockWhenClosed);
    }
}
