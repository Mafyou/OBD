namespace OBD.Mobile;

public partial class App : Application
{
    private readonly IAppCrashStateService _crashStateService;
    private readonly ICrashReportMailer _crashReportMailer;
    private readonly IShakeDetectionService _shakeDetectionService;
    private readonly INoteService _noteService;
    private bool _hasSweptPhotos;

    public App(
        IAppCrashStateService crashStateService,
        ICrashReportMailer crashReportMailer,
        IShakeDetectionService shakeDetectionService,
        IUndoService undoService,
        INoteService noteService)
    {
        _noteService = noteService;
        _crashStateService = crashStateService;
        _crashReportMailer = crashReportMailer;
        _shakeDetectionService = shakeDetectionService;

        LocalizationResourceManager.Instance.RestoreSavedCulture();
        InitializeComponent();
        UserAppTheme = AppTheme.Dark;

        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
        _shakeDetectionService.DoubleShakeDetected += OnDoubleShakeDetected;
        UndoToast.Attach(undoService);
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var services = IPlatformApplication.Current!.Services;
        bool onboardingDone = Preferences.Default.Get(OnboardingViewModel.OnboardingCompletedKey, false);
        Page startPage = onboardingDone
            ? services.GetRequiredService<AppShell>()
            : services.GetRequiredService<OnboardingPage>();

        var window = new Window(startPage);
        // Over the onboarding page on a first launch, over the Shell afterwards: the splash goes once that first page
        // is on display, whole. The name in Geist, the font of the app's titles (MauiProgram)
        if (onboardingDone)
            BrandSplash.ShowOver<PersonsPage>(window, "OBD", tagline: AppResources.GetString("Splash_Tagline"), nameFont: "GeistSemiBold",
                loadsAtStart: true);
        else
            BrandSplash.ShowOver<OnboardingPage>(window, "OBD", tagline: AppResources.GetString("Splash_Tagline"), nameFont: "GeistSemiBold");
        window.Destroying += (_, _) => _crashStateService.MarkAppClosedCleanly();
        return window;
    }

    protected override void OnStart()
    {
        base.OnStart();

        bool wasUnclean = _crashStateService.WasPreviousRunUnclean();
        string? pendingCrashDetails = wasUnclean ? _crashStateService.GetLastCrashDetails() : null;

        _crashStateService.MarkAppStarted();
        _shakeDetectionService.Start();

        if (!string.IsNullOrWhiteSpace(pendingCrashDetails))
            _ = SendPendingCrashReportAsync(pendingCrashDetails);

        // Once per process, before a note is opened: later, a photo just taken for a note not saved yet, or the one
        // of a note that « Annuler » can still bring back, is held by no note either
        if (!_hasSweptPhotos)
        {
            _hasSweptPhotos = true;
            _ = SweepPhotosAsync();
        }
    }

    private async Task SweepPhotosAsync()
    {
        try
        {
            await PhotoSource.ForgetLeftoversAsync();
            await Task.Run(_noteService.SweepPhotosAsync);

            // The copies the camera and the picker handed over, left by an app closed before they were read
            _ = await Task.Run(() => PickedPhotos.Sweep(Path.Combine(FileSystem.CacheDirectory, PickedPhotos.EssentialsFolder)));
        }
        catch (Exception)
        {
            // The photos left behind wait for the next launch
        }
    }

    protected override void OnSleep()
    {
        base.OnSleep();
        _shakeDetectionService.Stop();
    }

    protected override void OnResume()
    {
        base.OnResume();
        _shakeDetectionService.Start();
    }

    private async Task SendPendingCrashReportAsync(string details)
    {
        // The mail app opens above everything: not over the launch splash
        await BrandSplash.LetPopupThroughAsync();
        await _crashReportMailer.SendReportAsync(AppResources.GetString("CrashReport_EmailSubject"), details);
        _crashStateService.ClearCrashData();
    }

    private void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception exception && !CrashExceptionFilter.ShouldIgnore(exception))
            _crashStateService.RecordCrash(exception, "AppDomain.UnhandledException");
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        if (!CrashExceptionFilter.ShouldIgnore(e.Exception))
            _crashStateService.RecordCrash(e.Exception, "TaskScheduler.UnobservedTaskException");
        e.SetObserved();
    }

    private void OnDoubleShakeDetected(object? sender, EventArgs e) =>
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            // Shaking again while the logs are open must not stack a second logs page
            if (Shell.Current is not null && Shell.Current.CurrentPage is not LogsPage)
                await Shell.Current.GoToAsync(nameof(LogsPage));
        });
}
