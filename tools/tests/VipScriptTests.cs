using System.Text.RegularExpressions;

namespace CastleTests;

/// <summary>Who leaves for the VIP Quarters, who stays, and who learns to send them there: played on the text of the real scripts.</summary>
public class VipScriptTests
{
    const string Sent = "Sent", Posted = "Posted", Refused = "Refused", Resident = "Resident", Full = "Full";

    // ---- The one who is hit, and nobody else

    public static TheoryData<bool, int> EachOfThree => new() { { false, 0 }, { true, 0 }, { true, 1 }, { true, 2 } };

    /// <summary>With the framework, three follow and any of them may be hit, the last one the player talked to being another. Without it, the game knows one follower.</summary>
    [Theory, MemberData(nameof(EachOfThree))]
    public void Only_the_one_who_is_hit_leaves(bool framework, int hit)
    {
        var game = new VipGame(framework);
        var followers = Enumerable.Range(0, framework ? 3 : 1).Select(i => game.Follow("Follower " + i)).ToArray();
        var ownWay = game.Meet("Serana", teammate: true);
        if (framework) game.TalkTo(followers[^1]);
        game.Cast(followers[hit]);

        Assert.Equal([Sent], game.Said);
        Assert.Same(followers[hit], game.Chosen);
        Assert.Equal([followers[hit]], game.Dismissed);
        Assert.Same(followers[hit], game.OwnerOf(0));
        Assert.Equal("bed 0", followers[hit].Place);
        Assert.All(followers.Where((_, i) => i != hit).Append(ownWay), f => Assert.True(f.Teammate && f.Place == "road"));
        Assert.Null(game.OwnerOf(1));
    }

    /// <summary>The power goes the same way once it has found someone.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void The_power_sends_the_one_in_front(bool framework)
    {
        var game = new VipGame(framework);
        var first = game.Follow("First");
        var second = framework ? game.Follow("Second") : game.Meet("Second", teammate: true);
        game.UsePower(first);
        Assert.Equal([first], game.Dismissed);
        Assert.True(second.Teammate);
        Assert.Equal([Sent], game.Said);
    }

    // ---- Whatever makes them follow

    /// <summary>Someone that a mod nobody knows here makes follow, up to the highest priority a quest of a follower system was seen with: they leave on the spot, nobody leaves in
    /// their place, and they stay once their mod asks again.</summary>
    [Theory, InlineData(false, false, 60), InlineData(true, false, 60), InlineData(true, true, 60), InlineData(true, false, 99)]
    public void Someone_with_a_way_of_their_own_leaves_too(bool framework, bool imported, int priority)
    {
        var game = new VipGame(framework);
        var known = game.Follow("Known");
        var own = game.Meet("Own", teammate: true);
        own.CalledBy = priority;
        if (imported) game.Import(own);
        game.Cast(own);

        Assert.Equal([Sent], game.Said);
        Assert.Empty(game.Dismissed);
        Assert.True(known.Teammate && known.Place == "road");
        Assert.True(game.IsHeld(own));
        Gone(game, own);
        game.Notice(own);
        game.Later();
        for (int load = 0; load < 2; load++) game.Load();
        Gone(game, own);
    }

    static void Gone(VipGame game, VipGame.Person who)
    {
        Assert.False(who.Teammate);
        Assert.False(game.Follows(who));
        Assert.Equal("bed 0", who.Place);
        Assert.Same(who, game.OwnerOf(0));
    }

    /// <summary>Their mod makes them a teammate again from afar, as it does at each load: they stay all the same.</summary>
    [Fact]
    public void One_that_their_mod_takes_back_at_each_load_stays()
    {
        var game = new VipGame();
        var own = game.Meet("Own", teammate: true);
        own.CalledBy = 60;
        game.Cast(own);
        for (int load = 0; load < 3; load++)
        {
            (own.Teammate, own.Place) = (true, "beside the player, far away");
            game.Load();
            Gone(game, own);
        }
    }

    /// <summary>A mod that brings its follower back two seconds after they are out of sight, though they are dismissed.</summary>
    [Fact]
    public void One_who_is_brought_back_is_sent_again()
    {
        var game = new VipGame(framework: true);
        var one = game.Follow("One");
        game.Cast(one);
        Assert.False(game.IsHeld(one));
        (one.Place, one.CalledBy) = ("road", 60);
        game.Later();
        Assert.True(game.IsHeld(one));
        Gone(game, one);
    }

    /// <summary>Asked along in the room, whatever way their mod has: the hold lets go, and they are on the road like before.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void One_who_is_held_can_be_taken_along_again(bool toldToFollow)
    {
        var game = new VipGame();
        var own = game.Meet("Own", teammate: true);
        own.CalledBy = 60;
        game.Cast(own);
        game.Later();
        own.Place = "road"; // where the player is
        if (toldToFollow) own.Waits = 0;
        else own.Teammate = true;
        game.Notice(own);
        Assert.False(game.IsHeld(own));
        Assert.True(own.Teammate && game.Follows(own));
        Assert.Equal(0, own.Waits);
        game.Load();
        Assert.True(own.Teammate);

        game.Cast(own);
        Gone(game, own);
    }

    [Fact]
    public void A_bed_given_back_holds_nobody()
    {
        var game = new VipGame();
        var own = game.Meet("Own", teammate: true);
        own.CalledBy = 60;
        game.Cast(own);
        game.Quarters.Call("Release", 0);
        Assert.False(game.IsHeld(own));
        Assert.Null(game.OwnerOf(0));
        Assert.True(own.Teammate);
    }

    /// <summary>Leo Belmont: his quest lets go of him, as when he is told farewell, and he can be hired again.</summary>
    [Fact]
    public void Leo_leaves_the_quest_that_makes_him_follow()
    {
        var game = new VipGame(framework: true);
        var leo = game.MeetLeo();
        game.Cast(leo);
        Assert.Equal([Sent], game.Said);
        Assert.False(game.LeoIsRecruited);
        Assert.False(game.IsHeld(leo));
        Gone(game, leo);
    }

    /// <summary>The story of Dawnguard may keep her from being dismissed: she stops following all the same.</summary>
    [Theory, InlineData(true), InlineData(false)]
    public void Serana_leaves_the_way_of_her_own_quest(bool canBeDismissed)
    {
        var game = new VipGame(framework: true);
        var serana = game.MeetSerana(canBeDismissed);
        game.Cast(serana);
        Assert.Equal([Sent], game.Said);
        Assert.Equal([serana], game.Dismissed);
        Assert.False(game.IsHeld(serana));
        Gone(game, serana);
    }

    /// <summary>A version of the framework whose alias means something else: nobody else is dismissed by mistake, and the one who is sent leaves all the same.</summary>
    [Fact]
    public void A_framework_that_changed_dismisses_nobody_else()
    {
        var game = new VipGame(framework: true) { SpeakerName = "somethingElse" };
        var (first, second) = (game.Follow("First"), game.Follow("Second"));
        game.TalkTo(first);
        game.Cast(second);
        Assert.Equal([Sent], game.Said);
        Assert.Empty(game.Dismissed);
        Assert.True(first.Teammate);
        Assert.True(game.IsHeld(second));
        Gone(game, second);
    }

    // ---- The people of the castle

    /// <summary>A guard of the gate hired in the castle, then asked along with the framework.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void Someone_of_the_castle_who_follows_leaves_like_anyone_else(bool power)
    {
        var game = new VipGame(framework: true);
        var guard = game.Follow(game.Hire("Guard"));
        if (power) game.UsePower(guard);
        else game.Cast(guard);
        Assert.Equal([Sent], game.Said);
        Assert.Equal([guard], game.Dismissed);
        Gone(game, guard);
    }

    [Theory, InlineData(true, "post"), InlineData(false, "home")]
    public void Someone_of_the_castle_who_does_not_follow_goes_back_to_work(bool post, string place)
    {
        var game = new VipGame(framework: true);
        var guard = game.Hire("Guard", post: post);
        game.Cast(guard);
        Assert.Equal([Posted], game.Said);
        Assert.Same(guard, game.Chosen);
        Assert.Equal(place, guard.Place);
        Assert.Null(game.OwnerOf(0));
    }

    [Fact]
    public void Someone_whose_contract_ended_has_no_post()
    {
        var game = new VipGame(framework: true);
        var guard = game.Hire("Guard", paid: false);
        game.Cast(guard);
        Assert.Equal([Resident], game.Said);
        Assert.Equal("road", guard.Place);
    }

    [Fact]
    public void One_who_would_follow_leaves_from_where_they_stand()
    {
        var game = new VipGame();
        var friend = game.Meet("Friend");
        (friend.Candidate, friend.Rank) = (true, 3);
        game.Cast(friend);
        Assert.Equal([Sent], game.Said);
        Assert.Equal("bed 0", friend.Place);
    }

    /// <summary>Home, then on the road again: the same bed.</summary>
    [Fact]
    public void One_who_came_back_on_the_road_finds_their_bed_again()
    {
        var game = new VipGame(framework: true);
        var (first, second) = (game.Follow("First"), game.Follow("Second"));
        game.Cast(first);
        game.Cast(second);
        game.Follow(first);
        game.Cast(first);
        Assert.Equal([Sent, Sent, Sent], game.Said);
        Assert.Same(first, game.OwnerOf(0));
        Assert.Same(second, game.OwnerOf(1));
        Assert.Null(game.OwnerOf(2));
    }

    // ---- The ones it leaves alone

    [Theory]
    [InlineData("dead", "0F0301")]
    [InlineData("summoned", "0F0302")]
    [InlineData("animal", "0F0303")]
    [InlineData("guest", Resident)]
    [InlineData("stranger", Refused)]
    [InlineData("child", Refused)]
    [InlineData("friend who would not follow", Refused)]
    public void Anyone_else_is_left_alone_and_the_player_is_told_why(string kind, string answer)
    {
        LeavesAlone(kind, answer, (game, target) => game.Cast(target));
        LeavesAlone(kind, answer, (game, target) => game.UsePower(target));
    }

    static void LeavesAlone(string kind, string answer, Action<VipGame, VipGame.Person> send)
    {
        var game = new VipGame(framework: true);
        var companion = game.Follow("Companion");
        var target = kind switch { "dead" or "summoned" or "child" => game.Follow("Target"), _ => game.Meet("Target") };
        switch (kind)
        {
            case "dead": target.Dead = true; break;
            case "summoned": target.Commanded = true; break;
            case "animal": (target.Animal, target.Candidate, target.Rank) = (true, true, 3); break; // a dog dismissed before
            case "child": target.Child = true; break;
            case "guest": target.Resident = true; break;
            case "friend who would not follow": target.Rank = 4; break;
        }
        var (following, owners) = (target.Teammate, game.Owners);
        send(game, target);
        Assert.Equal([answer], game.Said);
        Assert.Equal("road", target.Place);
        Assert.Equal(following, target.Teammate);
        Assert.Equal(owners, game.Owners);
        Assert.Empty(game.Dismissed);
        Assert.True(companion.Teammate);
        if (answer.StartsWith("0F")) Assert.Same(target, game.Chosen); // the message names them
    }

    [Fact]
    public void No_bed_is_left()
    {
        var game = new VipGame();
        for (int bed = 0; bed < VipGame.Beds; bed++) game.House(game.Meet("Guest " + bed), bed);
        var one = game.Follow("One too many");
        game.Cast(one);
        Assert.Equal([Full], game.Said);
        Assert.True(one.Teammate && one.Place == "road");
        Assert.Empty(game.Dismissed);
        Assert.Equal(VipGame.Beds, game.Owners.Distinct().Count(o => o != one));
    }

    /// <summary>A dog on the road is a companion like another. The game keeps its animal apart: dismissing its follower instead would send the wrong one away.</summary>
    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)]
    public void An_animal_that_follows_leaves_like_anyone_else(bool framework, bool power)
    {
        var game = new VipGame(framework);
        var (person, dog) = (game.Follow("Person"), game.Follow("Dog", animal: true));
        if (power) game.UsePower(dog);
        else game.Cast(dog);
        Assert.Equal([Sent], game.Said);
        Assert.Equal([dog], game.Named);
        Assert.Equal([dog], game.Dismissed);
        Assert.False(dog.Teammate);
        Assert.Equal("bed 0", dog.Place);
        Assert.Same(dog, game.OwnerOf(0));
        Assert.True(person.Teammate && person.Place == "road");
    }

    /// <summary>Someone who has a bed and does not follow is sent back to it, from wherever they are: a dog dismissed before like the others.</summary>
    [Theory, InlineData(false, false), InlineData(false, true), InlineData(true, false), InlineData(true, true)]
    public void Whoever_has_a_bed_is_sent_back_to_it(bool animal, bool power)
    {
        var game = new VipGame(framework: true);
        var companion = game.Follow("Companion");
        var target = game.Meet("Target");
        target.Animal = animal;
        game.House(target, 1);
        if (power) game.UsePower(target);
        else game.Cast(target);
        Assert.Equal([Sent], game.Said);
        Assert.Equal("bed 1", target.Place);
        Assert.Same(target, game.OwnerOf(1));
        Assert.Null(game.OwnerOf(0));
        Assert.Empty(game.Dismissed);
        Assert.True(companion.Teammate);
    }

    // ---- Twice at once, and by others

    /// <summary>The spell in each hand: the second one lands while the first is at work.</summary>
    [Theory, InlineData("IsDead"), InlineData("IsPlayerTeammate"), InlineData("ForceRefTo"), InlineData("DismissFollower"), InlineData("MoveTo")]
    public void Two_hits_at_once_give_one_bed(string during)
    {
        var game = new VipGame(framework: true);
        var one = game.Follow("One");
        game.Meanwhile = (during, () => game.Cast(one));
        game.Cast(one);
        Assert.Null(game.Meanwhile);
        Assert.Equal([Sent], game.Said);
        Assert.Same(one, game.OwnerOf(0));
        Assert.Null(game.OwnerOf(1));
        Assert.Equal([one], game.Dismissed);
    }

    /// <summary>One companion, then another before the first has left: each goes to a bed of their own, and each message names the right one.</summary>
    [Theory, InlineData("IsDead"), InlineData("IsPlayerTeammate"), InlineData("ForceRefTo"), InlineData("GetName"), InlineData("IsChild"), InlineData("DismissFollower"), InlineData("MoveTo"), InlineData("Show")]
    public void Two_companions_hit_in_a_row_both_leave(string during)
    {
        var game = new VipGame(framework: true);
        var (one, two, three) = (game.Follow("One"), game.Follow("Two"), game.Follow("Three"));
        game.Meanwhile = (during, () => game.Cast(two));
        game.Cast(one);
        Assert.Null(game.Meanwhile);
        Assert.Equal([Sent, Sent], game.Said);
        Assert.Equal([one, two], game.Named);
        Assert.Equal([one, two], game.Dismissed);
        Assert.Equal([one, two], game.Owners.Where(o => o != null));
        Assert.True(three.Teammate);
    }

    /// <summary>The spell lands on someone while everyone is being sent: nobody gets two beds, and no bed gets two people.</summary>
    [Theory, InlineData("IsPlayerTeammate"), InlineData("ForceRefTo"), InlineData("DismissFollower"), InlineData("MoveTo")]
    public void The_spell_waits_until_everyone_is_sent(string during)
    {
        var game = new VipGame(framework: true);
        var (one, two, three) = (game.Follow("One"), game.Follow("Two"), game.Follow("Three"));
        game.Meanwhile = (during, () => game.Cast(three));
        game.SendAll(one, two);
        Assert.Null(game.Meanwhile);
        game.Cast(three);
        Assert.Equal([one, two, three], game.Owners.Where(o => o != null).OrderBy(o => o.Name.Length).ThenBy(o => Array.IndexOf([one, two, three], o)));
        Assert.Equal(3, game.Dismissed.Distinct().Count());
        Assert.Equal(3, game.Dismissed.Count);
    }

    /// <summary>One that took more than the five seconds does not free the one that stopped waiting for it.</summary>
    [Fact]
    public void A_late_end_leaves_the_next_one_alone()
    {
        var game = new VipGame();
        var (slow, next) = (game.Meet("Slow"), game.Meet("Next"));
        game.Quarters["Leaving"] = next;
        game.Quarters.Call("EndSending", slow);
        Assert.Same(next, game.Quarters["Leaving"]);
        game.Quarters.Call("EndSending", next);
        Assert.Null(game.Quarters["Leaving"]);
    }

    /// <summary>A sending that never ended, with no load since: the next one waits five seconds, then goes on.</summary>
    [Fact]
    public void A_lost_call_only_delays_the_others()
    {
        var game = new VipGame();
        var one = game.Follow("One");
        game.Quarters["Leaving"] = game.Meet("Lost");
        game.Cast(one);
        Assert.Equal([Sent], game.Said);
        Assert.Equal(50, game.Waited);
    }

    /// <summary>A save cut in the middle of a sending: the load frees whoever it was about.</summary>
    [Fact]
    public void A_call_that_a_save_lost_does_not_bar_the_way()
    {
        var game = new VipGame();
        var one = game.Follow("One");
        game.Quarters["Leaving"] = one;
        game.Load();
        game.Said.Clear();
        game.Cast(one);
        Assert.Equal([Sent], game.Said);
    }

    [Fact]
    public void A_follower_who_learned_the_spell_sends_nobody()
    {
        var game = new VipGame(framework: true);
        var (one, caster) = (game.Follow("One"), game.Follow("Caster"));
        game.Cast(one, caster);
        Assert.Empty(game.Said);
        Assert.True(one.Teammate);
    }

    /// <summary>The player sees the answer at once, the last bed being the only free one.</summary>
    [Fact]
    public void It_answers_at_once()
    {
        var game = new VipGame(framework: true);
        for (int bed = 0; bed < VipGame.Beds - 1; bed++) game.House(game.Meet("Guest " + bed), bed);
        var one = game.Follow("One");
        game.Cast(one);
        Assert.Equal([Sent], game.Said);
        Assert.InRange(game.Answered.Value, 1, ScriptTime.FramesPerSecond);
        Assert.InRange(game.Time.Frames, 1, 2 * ScriptTime.FramesPerSecond);
    }

    /// <summary>The tome of the room asks for it: whoever lost the spell, the power or both has them again, and hears nothing when there is nothing to give back.</summary>
    [Theory, InlineData(true, true), InlineData(true, false), InlineData(false, true), InlineData(false, false)]
    public void The_tome_gives_back_what_was_lost(bool spell, bool power)
    {
        var game = new VipGame();
        if (spell) game.Player.Spells.Add(game.Aimed);
        if (power) game.Player.Spells.Add(game.Power);
        Assert.Equal(!spell || !power, game.Quarters.Call("GiveSpells"));
        Assert.Equal(2, game.Player.Spells.Distinct().Count());
        Assert.Equal(2, game.Player.Spells.Count);
        Assert.Equal(false, game.Quarters.Call("GiveSpells"));
    }

    // ---- Who has the spell

    /// <summary>A save of 0.2.0 has the room and the power: its first load teaches the spell, the next ones say nothing.</summary>
    [Fact]
    public void An_older_save_learns_the_spell_on_its_first_load_and_once()
    {
        var game = new VipGame(owned: true);
        game.Player.Spells.Add(game.Power);
        for (int load = 0; load < 3; load++) game.Load();
        Assert.Equal([game.Power, game.Aimed], game.Player.Spells);
        Assert.Single(game.Told, t => t.Contains(VipGame.SpellName));
        Assert.Empty(game.Said);
    }

    [Fact]
    public void Nobody_learns_it_before_the_room_is_built()
    {
        var game = new VipGame(owned: false);
        game.Load();
        Assert.Empty(game.Player.Spells);
        Assert.Empty(game.Told);
        game.Own(true);
        Assert.Equal(2, game.Player.Spells.Distinct().Count());
        Assert.Equal(2, game.Player.Spells.Count);
    }

    /// <summary>Out of the hands too: a spell still held would send people behind the boards. The guests go home, as before.</summary>
    [Theory, InlineData(0), InlineData(1), InlineData(2)]
    public void It_goes_with_the_power(int hands)
    {
        var game = new VipGame(owned: true);
        game.Load();
        var guest = game.Meet("Guest");
        game.House(guest, 0);
        for (int hand = 0; hand < hands; hand++) game.Player.Hands[hand] = game.Aimed;
        game.Own(false);
        Assert.Empty(game.Player.Spells);
        Assert.All(game.Player.Hands, Assert.Null);
        Assert.Null(game.OwnerOf(0));
        game.Own(true);
        Assert.Equal(2, game.Player.Spells.Count);
    }

    /// <summary>A plugin without the spell: the room works as it did.</summary>
    [Fact]
    public void A_plugin_without_the_spell_keeps_the_power()
    {
        var game = new VipGame(owned: true) { HasAimed = false };
        game.Load();
        Assert.Equal([game.Power], game.Player.Spells);
    }

    /// <summary>What teaches the spell to an older save: each load asks for a whole pass of the works, and a whole pass applies every section.</summary>
    [Fact]
    public void Each_load_applies_the_section_of_the_room()
    {
        string works = File.ReadAllText(Path.Combine(Repository.Scripts, "BSC_Works.psc")).ReplaceLineEndings("\n");
        Assert.Matches(new Regex(@"^Function Loaded\(\)\n(?:\t.*\n)*?\tEverything = True\n", RegexOptions.Multiline), works);
        Assert.Contains("Int Count = Collect(Sections, akWaiting, 0, abFull)", works);
        Assert.Contains("ElseIf !abFull && akPurchase.IsUpToDate()", works);
    }
}
