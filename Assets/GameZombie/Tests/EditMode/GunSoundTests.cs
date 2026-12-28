using System;
using System.Linq;
using GameZombie.Client;
using GameZombie.Sim;
using NUnit.Framework;

namespace GameZombie.Tests
{
    public class GunSoundTests
    {
        [Test]
        public void EveryGunHasASoundOfItsOwn()
        {
            var config = new MatchConfig();
            WeaponId[] guns = Enum.GetValues(typeof(WeaponId)).Cast<WeaponId>().Where(w => !config.Weapons[(int)w].IsMelee).ToArray();
            AudioCue[] cues = guns.SelectMany(g => new[] { CombatAudio.Fire(g).Near, CombatAudio.Fire(g).Away }.Distinct())
                .Concat(guns.Where(g => g != WeaponId.Sawed).Select(g => CombatAudio.Reload(g))).ToArray();
            CollectionAssert.AllItemsAreUnique(cues);
            CollectionAssert.AreEqual(new[] { WeaponId.Crossbow }, guns.Where(g => CombatAudio.Fire(g).Near == CombatAudio.Fire(g).Away),
                "Nobody hears an arrow from far away.");
            Assert.AreEqual(CombatAudio.Reload(WeaponId.Shotgun), CombatAudio.Reload(WeaponId.Sawed), "The same shells go into both.");
            // As it was before there were more than three.
            Assert.AreEqual((AudioCue.PistolFire, AudioCue.PistolFireFar), CombatAudio.Fire(WeaponId.Pistol));
            Assert.AreEqual((AudioCue.ShotgunFire, AudioCue.ShotgunFireFar), CombatAudio.Fire(WeaponId.Shotgun));
        }
    }
}
