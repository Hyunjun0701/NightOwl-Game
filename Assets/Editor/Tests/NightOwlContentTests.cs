using System;
using System.Linq;
using NightOwl;
using NUnit.Framework;
using UnityEngine;

// EditMode tests for the release content layer: stages, threat tiers, unlock quests, accessibility maths,
// procedural meshes. Read-only: nothing here writes the player's save.
public class NightOwlContentTests
{
    // ------------------------------------------------------------ stages

    [Test]
    public void Stages_AreCompleteAndEscalate()
    {
        var all = NOStages.All;
        Assert.GreaterOrEqual(all.Length, 3);
        for (int s = 0; s < all.Length; s++)
        {
            var st = all[s];
            Assert.IsFalse(string.IsNullOrEmpty(st.name), "stage name");
            Assert.AreEqual(NOWaves.Waves.Length, st.waves.Length, $"stage {s} wave count");
            Assert.IsTrue(st.waves[st.waves.Length - 1].boss, $"stage {s} ends on a boss wave");
            foreach (var w in st.waves)
            {
                Assert.IsNotNull(w.gates);
                Assert.Greater(w.gates.Length, 0);
                Assert.IsNotNull(w.swarmKinds);
                Assert.Greater(w.swarmKinds.Length, 0);
                Assert.IsTrue(w.swarmKinds.All(NOHorde.IsFodder), "swarm kinds must be horde fodder");
            }
            if (s == 0) continue;
            // later stages are never easier, wave for wave
            for (int i = 0; i < st.waves.Length; i++)
            {
                Assert.GreaterOrEqual(st.waves[i].healthScale, all[s - 1].waves[i].healthScale - 1e-4f, $"stage {s} wave {i} toughness");
                Assert.GreaterOrEqual(st.waves[i].swarm, all[s - 1].waves[i].swarm, $"stage {s} wave {i} horde size");
            }
        }
    }

    [Test]
    public void Horde_SwellsWaveByWave()
    {
        // the street fills up as a run goes on: no wave streams fewer fodder, slower, or with fewer alive than the one before
        foreach (var st in NOStages.All)
            for (int i = 1; i < st.waves.Length; i++)
            {
                WaveDef a = st.waves[i - 1], b = st.waves[i];
                Assert.GreaterOrEqual(b.swarm, a.swarm, $"{st.name} wave {i + 1} horde size");
                Assert.GreaterOrEqual(b.swarmMax, a.swarmMax, $"{st.name} wave {i + 1} fodder alive at once");
                Assert.GreaterOrEqual(b.swarmRate, a.swarmRate, $"{st.name} wave {i + 1} flow");
            }
    }

    // levelling starts slow and speeds up: the first wave pays for three or four cards, and no wave for fewer than the
    // one before it (every kill's experience collected, no bonus)
    [Test]
    public void Leveling_SpeedsUpWaveByWave()
    {
        float bank = 0f, before = 1f, lastGain = 0f;
        int level = 1;
        for (int i = 0; i < NOWaves.Waves.Length; i++)
        {
            var w = NOWaves.Waves[i];
            bank += w.swarm * (float)w.swarmKinds.Average(k => EnemyDefs.Get(k).exp);
            foreach (var k in NOWaves.BuildSpawnList(w, new System.Random(1))) bank += EnemyDefs.Get(k).exp;
            while (bank >= NOGame.ExpNeeded(level)) bank -= NOGame.ExpNeeded(level++);
            float now = level + bank / NOGame.ExpNeeded(level);
            if (i == 0) Assert.That(now - before, Is.InRange(3f, 4.5f), "cards in the first wave");
            Assert.GreaterOrEqual(now - before, lastGain, $"wave {i + 1} pays for fewer cards than wave {i}");
            lastGain = now - before;
            before = now;
        }
    }

    [Test]
    public void Stages_DoNotMutateTheBaseCampaign()
    {
        float hp0 = NOWaves.Waves[0].healthScale;
        int swarm0 = NOWaves.Waves[0].swarm;
        var _ = NOStages.All;   // building the variants
        Assert.AreEqual(hp0, NOWaves.Waves[0].healthScale);
        Assert.AreEqual(swarm0, NOWaves.Waves[0].swarm);
        Assert.AreNotSame(NOWaves.Waves[0], NOStages.All[1].waves[0]);
    }

    // ------------------------------------------------------------ threat tiers

    [Test]
    public void ThreatTiers_TablesCoverEveryTier()
    {
        Assert.AreEqual(NOGame.MaxHeat + 1, NOGame.HeatNames.Length);
        Assert.AreEqual(NOGame.MaxHeat + 1, NOGame.HeatColors.Length);
        Assert.AreEqual(NOGame.MaxHeat + 1, NOGame.HeatMutators.Length);
    }

    // ------------------------------------------------------------ unlock quests

    [Test]
    public void Quests_HaveUniqueIdsAndValidUnlocks()
    {
        var ids = NOQuests.All.Select(q => q.id).ToList();
        Assert.AreEqual(ids.Count, ids.Distinct().Count(), "duplicate quest id");
        foreach (var q in NOQuests.All.Where(q => q.unlock != null))
        {
            var parts = q.unlock.Split(':');
            Assert.AreEqual(2, parts.Length, q.id);
            if (parts[0] == "class") Assert.IsTrue(Enum.TryParse(parts[1], out PlayerClass _), $"{q.id}: unknown class {parts[1]}");
            else if (parts[0] == "skill") Assert.Contains(parts[1], NOPassives.Ids, $"{q.id}: unknown skill");
            else Assert.Fail($"{q.id}: unknown unlock kind {parts[0]}");
            Assert.IsNotNull(NOQuests.UnlockLabel(q), q.id);
        }
        // the two starting operatives are never locked
        Assert.IsNull(NOQuests.UnlockQuestOf("class:" + PlayerClass.Rifleman));
        Assert.IsNull(NOQuests.UnlockQuestOf("class:" + PlayerClass.Samurai));
    }

    // ------------------------------------------------------------ colour-vision assist

    [Test]
    public void ColorAssist_OffIsIdentityAndGreysStayGrey()
    {
        int saved = NOSettings.ColorAssist;
        try
        {
            NOSettings.ColorAssist = 0;
            Assert.AreEqual(Matrix4x4.identity, NOSettings.ColorAssistMatrix);
            for (int mode = 1; mode <= 3; mode++)
            {
                NOSettings.ColorAssist = mode;
                var m = NOSettings.ColorAssistMatrix;
                Assert.AreNotEqual(Matrix4x4.identity, m, $"mode {mode} does something");
                // neutral colours are untouched by daltonisation (each row sums to 1)
                for (int r = 0; r < 3; r++) Assert.AreEqual(1f, m[r, 0] + m[r, 1] + m[r, 2], 0.02f, $"mode {mode} row {r}");
            }
        }
        finally { NOSettings.ColorAssist = saved; }
    }

    // ------------------------------------------------------------ procedural meshes

    [Test]
    public void RingMesh_IsClosedAndSized()
    {
        var m = NOMaterials.RingMesh(2f, 0.2f, 16, 0.6f);
        Assert.Greater(m.triangles.Length, 0);
        Assert.AreEqual(0, m.triangles.Length % 3);
        Assert.AreEqual(2.1f, m.bounds.extents.x, 0.05f);
        Assert.AreEqual(0.1f, m.bounds.extents.y, 0.01f);
        foreach (var n in m.normals) Assert.AreEqual(1f, n.magnitude, 1e-3f);
        Assert.AreSame(m, NOMaterials.RingMesh(2f, 0.2f, 16, 0.6f), "cached");
    }

    [Test]
    public void Lathe_FacesPointOutward()
    {
        var m = NOMaterials.Lathe("test", new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) }, 12);
        var v = m.vertices; var n = m.normals; var t = m.triangles;
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 c = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
            if (c.sqrMagnitude < 1e-10f) continue;   // degenerate cap sliver at the axis
            Assert.Greater(Vector3.Dot(c, n[t[i]]), 0f, "winding matches the normal");
        }
        Assert.AreEqual(1f, m.bounds.extents.x, 0.01f);
    }
}
