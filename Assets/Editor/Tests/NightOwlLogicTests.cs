using System.Collections.Generic;
using System.Linq;
using NightOwl;
using NightOwl.Net;
using NUnit.Framework;
using UnityEngine;

// EditMode unit tests for the pure game logic (no scene / rendering needed).
// Batch: Unity.exe -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml
public class NightOwlLogicTests
{
    // ------------------------------------------------------------ spatial grid

    readonly List<GameObject> spawned = new List<GameObject>();

    [TearDown]
    public void Cleanup()
    {
        foreach (var go in spawned) if (go != null) Object.DestroyImmediate(go);
        spawned.Clear();
    }

    NOEnemy MakeEnemy(Vector3 pos)
    {
        var go = new GameObject("test enemy");
        go.transform.position = pos;
        spawned.Add(go);
        return go.AddComponent<NOEnemy>();
    }

    [Test]
    public void SpatialGrid_QueryMatchesBruteForce()
    {
        var rng = new System.Random(3);
        var list = new List<NOEnemy>();
        for (int i = 0; i < 400; i++)
            list.Add(MakeEnemy(new Vector3((float)rng.NextDouble() * 180f - 90f, 0f, (float)rng.NextDouble() * 180f - 90f)));
        NOSpatialGrid.Rebuild(list, 96f);
        Assert.AreEqual(400, NOSpatialGrid.Count);
        var buf = new NOEnemy[512];
        for (int q = 0; q < 50; q++)
        {
            var p = new Vector3((float)rng.NextDouble() * 160f - 80f, 0f, (float)rng.NextDouble() * 160f - 80f);
            float r = 2f + (float)rng.NextDouble() * 20f;
            int n = NOSpatialGrid.Query(p, r, buf);
            var expected = list.Where(e => { var d = e.transform.position - p; return d.x * d.x + d.z * d.z <= r * r; }).ToList();
            Assert.AreEqual(expected.Count, n, $"query {q} r={r}");
            CollectionAssert.AreEquivalent(expected, buf.Take(n).ToList());
        }
    }

    [Test]
    public void SpatialGrid_ClampsOutOfBoundsPositions()
    {
        var list = new List<NOEnemy> { MakeEnemy(new Vector3(500f, 0f, 500f)), MakeEnemy(new Vector3(-500f, 0f, -500f)) };
        NOSpatialGrid.Rebuild(list, 96f);
        var buf = new NOEnemy[8];
        Assert.AreEqual(1, NOSpatialGrid.Query(new Vector3(500f, 0f, 500f), 1f, buf));
    }

    // ------------------------------------------------------------ waves

    [Test]
    public void Campaign_SpawnListHasExactCountsAndWalkerLead()
    {
        foreach (var w in NOWaves.Waves)
        {
            var list = NOWaves.BuildSpawnList(w, new System.Random(1));
            Assert.AreEqual(w.Total, list.Count);
            Assert.AreEqual(w.titans, list.Count(k => k == EnemyKind.Titan));
            Assert.AreEqual(w.runners, list.Count(k => k == EnemyKind.Runner));
            for (int i = 0; i < Mathf.Min(4, list.Count); i++) Assert.AreEqual(EnemyKind.Walker, list[i], "the first enemies should be walkers");
        }
    }

    [Test]
    public void Endless_IsDeterministicPerSeed()
    {
        var a = new EndlessWaves(42);
        var b = new EndlessWaves(42);
        for (int n = 0; n < 60; n++)
        {
            Assert.AreEqual(a.Get(n).Total, b.Get(n).Total);
            Assert.AreEqual(a.Get(n).subtitle, b.Get(n).subtitle);
        }
    }

    [Test]
    public void Endless_ScalesAndRespectsCaps()
    {
        var src = new EndlessWaves(7);
        Assert.IsTrue(src.Infinite);
        Assert.IsFalse(src.IsFinal(1000));
        float lastHealth = 0f;
        for (int n = 0; n < 100; n++)
        {
            var w = src.Get(n);
            Assert.GreaterOrEqual(w.healthScale, lastHealth, "health scale never drops");
            lastHealth = w.healthScale;
            Assert.LessOrEqual(w.maxAlive, 120, "alive cap keeps late waves playable");
            Assert.GreaterOrEqual(w.spawnInterval, 0.08f, "spawn pacing floor");
            Assert.AreEqual((n + 1) % 5 == 0, w.boss, $"boss every 5th wave (n={n})");
            Assert.AreEqual(w.boss, w.titans > 0);
            Assert.LessOrEqual(w.eliteChance, 0.3f);
            Assert.That(w.swarm, Is.InRange(130, 2400), $"horde size (n={n})");
        }
        Assert.Greater(src.Get(40).Total, src.Get(5).Total);
    }

    [Test]
    public void Campaign_SourceEndsOnFinalWave()
    {
        var c = new CampaignWaves();
        Assert.IsFalse(c.Infinite);
        Assert.IsTrue(c.IsFinal(NOWaves.Waves.Length - 1));
        Assert.IsNull(c.Get(NOWaves.Waves.Length));
    }

    // ------------------------------------------------------------ network serialisation

    [Test]
    public void NetWriterReader_RoundTrip()
    {
        var w = new NetWriter();
        w.Begin(NetMsg.EnemySnap);
        w.UShort(65000);
        w.Short(-1234);
        w.Int(-987654321);
        w.Float(3.14159f);
        w.Pos(new Vector3(-91.237f, 12.5f, 88.01f));
        w.Angle(270f);
        w.Unit(0.5f);
        w.Bool(true);
        w.String("올빼미 NightOwl");
        var r = new NetReader(w.Buffer, w.Length);
        Assert.AreEqual((byte)NetMsg.EnemySnap, r.Byte());
        Assert.AreEqual(65000, r.UShort());
        Assert.AreEqual(-1234, r.Short());
        Assert.AreEqual(-987654321, r.Int());
        Assert.AreEqual(3.14159f, r.Float(), 1e-6f);
        var p = r.Pos();
        Assert.AreEqual(-91.24f, p.x, 0.011f);
        Assert.AreEqual(12.5f, p.y, 0.011f);
        Assert.AreEqual(88.01f, p.z, 0.011f);
        Assert.AreEqual(270f, r.Angle(), 1.5f);
        Assert.AreEqual(0.5f, r.Unit(), 0.005f);
        Assert.IsTrue(r.Bool());
        Assert.AreEqual("올빼미 NightOwl", r.String());
        Assert.IsFalse(r.More);
    }

    [Test]
    public void NetWriter_GrowsPastInitialBuffer()
    {
        var w = new NetWriter();
        w.Begin(NetMsg.EnemySnap);
        for (int i = 0; i < 10000; i++) w.Int(i);
        var r = new NetReader(w.Buffer, w.Length);
        r.Byte();
        for (int i = 0; i < 10000; i++) Assert.AreEqual(i, r.Int());
    }

    // ------------------------------------------------------------ data tables

    [Test]
    public void EnemyDefs_CoverEveryKind()
    {
        foreach (EnemyKind k in System.Enum.GetValues(typeof(EnemyKind)))
        {
            var d = EnemyDefs.Get(k);
            Assert.Greater(d.maxHealth, 0f, k.ToString());
            Assert.Greater(d.speed, 0f, k.ToString());
            Assert.Greater(d.bounty, 0, k.ToString());
        }
        Assert.AreEqual(System.Enum.GetValues(typeof(EnemyKind)).Length, EnemyDefs.Count);
    }

    [Test]
    public void Classes_EveryClassHasAbilityAndParses()
    {
        foreach (var def in NOClasses.All)
        {
            var ab = def.makeAbility();
            Assert.IsNotNull(ab, def.nameEn);
            Assert.Greater(ab.Cooldown, 0f, def.nameEn);
            Assert.AreEqual(def.id, NOClasses.Parse(def.id.ToString().ToLowerInvariant(), PlayerClass.Rifleman));
        }
        Assert.AreEqual(PlayerClass.Sniper, NOClasses.Parse("nonsense", PlayerClass.Sniper));
    }

    [Test]
    public void PlayerStats_Defaults()
    {
        var s = new PlayerStats();
        Assert.AreEqual(1f, s.damageMult);
        Assert.AreEqual(2f, s.headshotMult);
        Assert.AreEqual(0f, s.lifeOnKill);
    }

    [Test]
    public void ScratchSets_AreReturnedCleared()
    {
        var a = NOScratch.RentSet();
        a.Add(null);
        NOScratch.Return(a);
        var b = NOScratch.RentSet();
        Assert.AreSame(a, b);
        Assert.AreEqual(0, b.Count);
        NOScratch.Return(b);
    }

    // the master bus leaves quiet sound alone and may never hand the device a sample past full scale, however loud the input
    [Test]
    public void MasterBus_PassesQuietSoundAndNeverClips()
    {
        Assert.AreEqual(0.1f, NOMasterBus.Shape(0.1f), 1e-6f);
        Assert.AreEqual(-NOMasterBus.Shape(0.5f), NOMasterBus.Shape(-0.5f), 1e-6f);
        float previous = 0f;
        for (float x = 0f; x <= 20f; x += 0.01f)
        {
            float y = NOMasterBus.Shape(x);
            Assert.LessOrEqual(y, 1f, $"input {x}");
            Assert.GreaterOrEqual(y, previous, $"louder in must not come out quieter (input {x})");
            previous = y;
        }
    }

    // the master bus goes on the listener that is on: the title camera's is switched off once a run starts, and on
    // that one the bus does nothing
    [Test]
    public void Audio_LiveListenerIsNeverASwitchedOffOne()
    {
        var title = new GameObject("title listener");
        var view = new GameObject("view listener");
        spawned.Add(title);
        spawned.Add(view);
        var off = title.AddComponent<AudioListener>();
        off.enabled = false;
        var on = view.AddComponent<AudioListener>();
        var live = NOAudio.LiveListener();
        Assert.IsNotNull(live);
        Assert.IsTrue(live.enabled && live.gameObject.activeInHierarchy);
        Assert.AreNotSame(off, live);
        on.enabled = false;
        Assert.AreNotSame(off, NOAudio.LiveListener());
        Assert.AreNotSame(on, NOAudio.LiveListener());
    }

    // a T-pose right hand (arm out along +X, palm down, thumb side forward): the blade must leave the fist forward,
    // its edge away from the wrist, and the grip must sit on the palm side, not on the back of the hand
    [Test]
    public void FistGrip_BladeLeavesTheThumbSideOfTheFist()
    {
        Vector3 hand = new Vector3(0.7f, 1.4f, 0f), mid = new Vector3(0.78f, 1.4f, 0f);
        NightOwl.Net.NORemotePlayer.FistGrip(hand, mid, new Vector3(0.78f, 1.4f, 0.025f), new Vector3(0.78f, 1.4f, -0.03f), out var at, out var rot);
        Assert.Greater(Vector3.Dot(rot * Vector3.forward, Vector3.forward), 0.99f, "blade direction");
        Assert.Greater(Vector3.Dot(rot * Vector3.down, Vector3.right), 0.99f, "cutting edge");
        Assert.Less(at.y, hand.y, "the grip lies under the palm");
        Vector3 fist = at + rot * Vector3.forward * 0.15f;
        Assert.Less(Vector3.Distance(fist, Vector3.Lerp(hand, mid, 0.8f)), 0.04f, "the fist closes around the grip");
    }

    // the key settings page indexes names and defaults by action: a new action (View) must add both
    [Test]
    public void Keys_EveryActionHasNameAndDefault()
    {
        int actions = System.Enum.GetValues(typeof(NOKeys.Action)).Length;
        Assert.AreEqual(actions, NOKeys.Names.Length);
        Assert.AreEqual(actions, NOKeys.Count);
        Assert.AreEqual((int)NOKeys.Action.View, actions - 1);
    }
}
