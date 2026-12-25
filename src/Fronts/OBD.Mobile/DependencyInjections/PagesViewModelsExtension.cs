namespace OBD.Mobile.DependencyInjections;

public static class PagesViewModelsExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddPagesViewModels()
        {
            services.AddSingleton<AppShell>();
            services.AddSingletonWithShellRoute<OnboardingPage, OnboardingViewModel>(nameof(OnboardingPage));
            services.AddSingletonWithShellRoute<PersonsPage, PersonsViewModel>(nameof(PersonsPage));
            // Built for each visit, as the note and the visual: the query of the route is applied once per page
            services.AddTransientWithShellRoute<PersonDetailsPage, PersonDetailsViewModel>(nameof(PersonDetailsPage));
            services.AddTransientWithShellRoute<SectorDetailsPage, SectorDetailsViewModel>(nameof(SectorDetailsPage));
            services.AddSingletonWithShellRoute<NotesPage, NotesViewModel>(nameof(NotesPage));
            services.AddSingletonWithShellRoute<NotesSectorPage, NotesSectorViewModel>(nameof(NotesSectorPage));
            services.AddTransientWithShellRoute<NoteDetailPage, NoteDetailViewModel>(nameof(NoteDetailPage));
            services.AddTransientWithShellRoute<SketchDetailsPage, SketchDetailsViewModel>(nameof(SketchDetailsPage));
            // No view model: it only shows the photo it is given
            services.AddTransient<PhotoPage>();
            Routing.RegisterRoute(nameof(PhotoPage), typeof(PhotoPage));
            services.AddSingletonWithShellRoute<SearchPage, SearchViewModel>(nameof(SearchPage));
            services.AddSingletonWithShellRoute<ParametersPage, ParametersViewModel>(nameof(ParametersPage));
            services.AddSingletonWithShellRoute<SensitiveNotesPage, SensitiveNotesViewModel>(nameof(SensitiveNotesPage));
            services.AddTransientWithShellRoute<LogsPage, LogsViewModel>(nameof(LogsPage));
            return services;
        }
    }
}