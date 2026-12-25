namespace OBD.Mobile.Lib.DependencyInjections;

public static class ServicesExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddServices()
        {
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<IPersonService, PersonService>();
            services.AddSingleton<INoteService, NoteService>();
            services.AddSingleton<ISectorService, SectorService>();
            services.AddSingleton<INoteLinkService, NoteLinkService>();
            services.AddSingleton<IWorkHabitsService, WorkHabitsService>();
            services.AddSingleton<IDataExportService, DataExportService>();
            services.AddSingleton<IUndoService, UndoService>();
            services.AddSingleton<INotePhotoStore>(_ => new NotePhotoStore(Path.Combine(FileSystem.AppDataDirectory, NotePhotoStore.FolderName)));
            services.AddSingleton<IAppCrashStateService>(_ => new AppCrashStateService(FileSystem.AppDataDirectory));
            services.AddSingleton<ICrashReportMailer, CrashReportMailer>();
            services.AddSingleton<IShakeDetectionService, ShakeDetectionService>();
            return services;
        }
    }
}