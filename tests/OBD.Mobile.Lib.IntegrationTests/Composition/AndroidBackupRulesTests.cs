namespace OBD.Mobile.Lib.IntegrationTests.Composition;

/// <summary>
/// What Android backs up of the app: everything as before (the database, the preferences), except the photos of the
/// notes, which soon pass the size over which Android stops backing up the app at all. The rules are files of the
/// Android head; they must name the folder the photos are really kept in.
/// </summary>
public class AndroidBackupRulesTests
{
    private static string AndroidFolder([CallerFilePath] string testFile = "") => Path.GetFullPath(Path.Combine(
        Path.GetDirectoryName(testFile)!, "..", "..", "..", "src", "Fronts", "OBD.Mobile", "Platforms", "Android"));

    private static XElement Rules(string name) => XDocument.Load(Path.Combine(AndroidFolder(), "Resources", "xml", name)).Root!;

    private static void ShouldOnlyLeaveThePhotosOut(XElement section)
    {
        section.Elements("include").ShouldBeEmpty();
        var excluded = section.Elements("exclude").ShouldHaveSingleItem();
        excluded.Attribute("domain")!.Value.ShouldBe("file");
        excluded.Attribute("path")!.Value.ShouldBe(NotePhotoStore.FolderName);
    }

    [Fact]
    public void Manifest_ShouldKeepTheBackup_AndPointAtTheRules()
    {
        XNamespace android = "http://schemas.android.com/apk/res/android";
        var application = XDocument.Load(Path.Combine(AndroidFolder(), "AndroidManifest.xml")).Root!.Element("application").ShouldNotBeNull();

        application.Attribute(android + "allowBackup")!.Value.ShouldBe("true");
        application.Attribute(android + "dataExtractionRules").ShouldNotBeNull().Value.ShouldBe("@xml/data_extraction_rules");
        application.Attribute(android + "fullBackupContent").ShouldNotBeNull().Value.ShouldBe("@xml/backup_rules");
    }

    [Fact]
    public void DataExtractionRules_ShouldLeaveOnlyThePhotosOut_OfTheCloudBackupAndOfATransfer()
    {
        var rules = Rules("data_extraction_rules.xml");

        rules.Name.LocalName.ShouldBe("data-extraction-rules");
        ShouldOnlyLeaveThePhotosOut(rules.Element("cloud-backup").ShouldNotBeNull());
        ShouldOnlyLeaveThePhotosOut(rules.Element("device-transfer").ShouldNotBeNull());
    }

    [Fact]
    public void BackupRules_ShouldLeaveOnlyThePhotosOut_OnAndroid11AndEarlier()
    {
        var rules = Rules("backup_rules.xml");

        rules.Name.LocalName.ShouldBe("full-backup-content");
        ShouldOnlyLeaveThePhotosOut(rules);
    }
}
