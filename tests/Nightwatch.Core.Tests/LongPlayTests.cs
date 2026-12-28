using System;
using System.Linq;
using Nightwatch.Core;
using Xunit;

/// <summary>
/// Whole campaigns played by a simple robot, to find crashes and dead ends that single rules tests miss.
/// The robot plays badly, so the results say nothing about how hard the game is for a person.
/// </summary>
public class LongPlayTests
{
    private const int Days = 120;

    private static readonly MissionBook Book = MissionBook.Load(Maps.Data("blocks.json"), Maps.Data("missions.json"));

    private static Campaign New(ulong seed, int difficulty) => Campaign.New(
        CampaignRules.Load(Maps.Data("campaign.json"), "campaign.json"), Maps.Roster().Recruit,
        WorldRules.Load(Maps.Data("world.json"), "world.json"), WorldMap.Load(Maps.Data("coast.json"), "coast.json"),
        seed, difficulty: difficulty);

    private static Campaign Reloaded(Campaign c)
    {
        var state = SaveGame.Read(new SaveGame(2, c.State, null).Write()).Campaign!;
        return new Campaign(c.Rules, Maps.Roster().Recruit, c.World, c.Map, state);
    }

    /// <summary>Everyone fires at whatever can be seen, then ends the turn. After 20 turns the squad leaves.</summary>
    private static Battle Fight(Battle battle)
    {
        for (int turn = 0; turn < 20 && battle.Winner is null; turn++)
        {
            foreach (var soldier in battle.Units.Where(u => u.Faction == Faction.Player && u.Active).ToList())
            {
                var aliens = battle.Units.Where(u => u.Faction == Faction.Alien && u.Active && Sight.CanSee(battle, soldier, u));
                foreach (var alien in aliens.ToList())
                {
                    if (battle.Winner is not null || !soldier.Active) break;
                    if (soldier.Type.PsiSkill > 0) battle.PsiAttack(soldier, alien, PsiAttackKind.Panic);
                    if (alien.Active) battle.Fire(soldier, alien, FireModeKind.Snap);
                }
            }

            if (battle.Winner is null) battle.EndTurn();
            // Every few turns the battle goes through a save, as a player's would.
            if (turn % 5 == 4) battle = Battle.Restore(SaveGame.Read(new SaveGame(2, null, battle.Save()).Write()).Battle!, Maps.Rules(), Maps.Armory());
        }

        if (battle.Winner is null) battle.Abort();
        return battle;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void LongCampaignsRunWithoutCrashingOrSticking(int difficulty)
    {
        int battles = 0, won = 0, days = 0;
        for (ulong seed = 1; seed <= 2; seed++)
        {
            var c = New(seed, difficulty);
            var steps = 0;
            while (c.State.Day < Days && c.State.Lost is null && !c.State.Won)
            {
                Assert.True(++steps < 20000);

                if (c.SiteReached is { } site)
                {
                    var battle = c.Deploy(site, c.SquadFor(site), Book, Maps.Data("terrain.json"), Maps.Roster(), Maps.Rules(), Maps.Armory());
                    if (battle is not null)
                    {
                        c.BeginMission(battle);
                        battle = Fight(battle);
                        var outcome = c.Finish(battle);
                        battles++;
                        if (outcome.Won) won++;
                        continue;
                    }

                    // Nobody fit to go: the base falls, or the site is left to time out.
                    c.Overrun();
                    if (c.State.Lost is null) c.NextDay();
                    continue;
                }

                foreach (var ufo in c.State.Ufos.Where(u => u.Detected).ToList())
                    foreach (var craft in c.State.Craft.Where(k => k.Status == CraftStatus.Home).ToList())
                        if (c.CanSend(craft, ufo)) c.Send(craft, ufo);

                if (c.State.Fight is not null)
                {
                    for (int tick = 0; c.State.Fight is not null; tick++)
                    {
                        Assert.True(tick < 5000);
                        c.FightTick();
                    }

                    continue;
                }

                var before = (c.State.Day, c.State.Minute);
                c.Advance(30);
                // Time must move, or something must be waiting for the player.
                Assert.True(before != (c.State.Day, c.State.Minute) || c.SiteReached is not null || c.State.Fight is not null
                    || c.State.Lost is not null || c.State.Won);

                if (c.State.Day != before.Day)
                {
                    foreach (var id in new[] { "rifle_clip", "rifle_clip", "grenade", "rifle" })
                        if (c.Stock(id) < 16) c.Buy(id);
                    if (c.State.Soldiers.Count < 8) c.Hire("soldier");
                    if (c.State.Day % 30 == 0) c = Reloaded(c);
                }
            }

            days += c.State.Day;
        }

        Console.WriteLine($"difficulty {difficulty}: {days / 2} days on average, {won} of {battles} battles won");
        Assert.True(battles > 0);
    }
}
