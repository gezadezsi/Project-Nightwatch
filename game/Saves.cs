using Godot;
using Nightwatch.Core;

namespace Nightwatch.Game;

/// <summary>
/// The save files in the player's folder: one for the campaign, which also holds a mission under way,
/// and one for a quick battle.
/// </summary>
public static class Saves
{
    private const string CampaignFile = "user://campaign.json";
    private const string QuickFile = "user://battle.json";

    public static string Folder => OS.GetUserDataDir();

    public static bool HasCampaign => FileAccess.FileExists(CampaignFile);
    public static bool HasQuickBattle => FileAccess.FileExists(QuickFile);

    /// <summary>Saves the campaign, or the quick battle when there is none.</summary>
    public static void Write(Battle? battle = null)
    {
        var campaign = Settings.Campaign;
        if (campaign is null && battle is null) return;

        var path = campaign is null ? QuickFile : CampaignFile;
        var save = new SaveGame(1, campaign?.State, battle?.Save());
        // Written aside first, so a crash cannot leave half a file.
        using (var file = FileAccess.Open(path + ".tmp", FileAccess.ModeFlags.Write))
            file.StoreString(save.Write());
        DirAccess.RenameAbsolute(path + ".tmp", path);
    }

    /// <summary>Restores a save into the settings and returns the scene to open. Throws if it cannot be read.</summary>
    public static string Load(bool campaign)
    {
        var save = SaveGame.Read(FileAccess.GetFileAsString(campaign ? CampaignFile : QuickFile));
        Settings.Campaign = save.Campaign is null
            ? null
            : new Campaign(GameFiles.LoadCampaignRules(), GameFiles.LoadRoster().Recruit, save.Campaign);
        Settings.Battle = save.Battle is null
            ? null
            : Battle.Restore(save.Battle, GameFiles.LoadCombat(), GameFiles.LoadArmory());
        return Settings.Battle is null ? "res://BaseScreen.tscn" : "res://BattleScene.tscn";
    }
}
