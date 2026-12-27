using GameZombie.Sim;

namespace GameZombie.Client
{
    /// <summary>Who can be heard, named as in tools/audio/voice/lines.json. The first six are the survivors in the order of their ids.</summary>
    public enum Speaker : byte { S1, S2, S3, S4, S5, S6, Ward, Radio, Showman }

    /// <summary>The occasion of a line, named as in lines.json. CFG_Barks saves the number: a new one goes to the end of its group.</summary>
    public enum Bark : byte
    {
        None,
        // Survivors.
        Reload, HordeComing, SeeHelmet, SeeSpeaker, SeeMannequin, SeeGuard, SeeShowman, HelmetOff, SpeakerBroken, Downed, HelpMe, Reviving, Revived,
        Thanks, FriendlyFire, LowHealth, LowAmmo, OutOfAmmo, FoundAmmo, FoundMedkit, HealingYou, GateOpening, CabinetOpen, CardPicked, RadioFound,
        HoldTheLine, AlmostThere, RescueHere, RunToIt, MateDied, LastAlive, QuietNow, Relief, Joke, SafeRoom, CloseTheDoor, RouteChoice, BossLure,
        BossSwitch, BossShoot, BossLidded, BossEnraged, BossDead, Answer,
        // The cable and the porter.
        SeeCable, CableCharge, Shocked, CableDead, SeePorter, PorterWindup, BasketBroken, BasketsGone, Thrown, PorterDead,
        // What a player says on the wheel, in the order of QuickWord. BarkDirector never asks for these.
        QuickGo, QuickWait, QuickFollow, QuickCareful, QuickMedkit, QuickThanks, QuickSorry, QuickQuiet,
        // The loudspeakers of the ward.
        Announce = 64,
        // The radio.
        RadioAnswer = 72, RadioWait, RadioHalf, RadioNear, RadioArrive, RadioLost,
        // The boss.
        Greeting = 80, Taunt, Lottery, LureVoice, Hurt, SpeakerDown, Chorus, Rage, Death
    }

    internal static class Barks
    {
        public const int Count = (int)Bark.Death + 1, Speakers = (int)Speaker.Showman + 1, TeamSize = (int)Speaker.S6 + 1;

        public static bool IsOfTheTeam(Bark bark) => bark < Bark.Announce;
        /// <summary>A player decides about it, so there is no rule for it.</summary>
        public static bool IsOfTheWheel(Bark bark) => bark >= Bark.QuickGo && bark <= Bark.QuickQuiet;
        public static Bark Of(QuickWord word) => Bark.QuickGo + (word - QuickWord.Go);

        /// <summary>Who says it, when it is nobody of the team.</summary>
        public static Speaker OwnerOf(Bark bark) => bark == Bark.Announce ? Speaker.Ward : bark <= Bark.RadioLost ? Speaker.Radio : Speaker.Showman;
    }
}
