using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

namespace NightOwl
{
    // -autotest-balance: the run played through by the trailer's driver (it moves, kites and uses the kit) with none of
    // the stationary run's turrets, test loot or healing, for the numbers a balance pass needs. One line a wave: how
    // long it took, the level it ended at, the kills, the health lost and how often the operative went down. A run
    // that ended at the first death would say nothing of the later waves, so the operative is stood back up at full
    // health and the fall is counted. The driver takes the first card of every level-up (a build left to chance; with
    // -autotest-build it takes the weapon, then the damage tome, then a skill, as a player after damage would), opens
    // no chest and sweeps up the loot every few seconds as a player walking through it would. -autotest-speed N plays
    // it N times faster.
    public partial class NOAutoTest
    {
        bool balance;

        IEnumerator Balance()
        {
            balance = trailer = true;   // Update hands the controls to TrailerDrive
            NOPlayer.TestInvulnerable = true;
            var game = NOGame.Instance;
            yield return new WaitForSecondsRealtime(1f);
            game.StartGame();
            trailerCentre = trailerStart = game.Arena.playerStart;
            if (NOArena.IsCity)
            {
                trailerCentre = game.Arena.CorePosition + new Vector3(0f, -3.2f, 0f);
                trailerStart = trailerCentre + new Vector3(0f, 0f, -8.5f);
                if (NavMesh.SamplePosition(trailerStart, out var ground, 6f, NavMesh.AllAreas)) trailerStart = ground.position;
                game.Player.Teleport(trailerStart, Vector3.forward);
            }
            while (game.State != GameState.Ready) yield return null;
            NOInput.Bot = bot;
            var p = game.Player;
            Log($"balance class={game.SelectedClass} stage={NOStages.Current.name} mode={game.Mode} speed={speed}");
            int wave = -1, logged = -1, level = 1, kills = 0, downs = 0, allDowns = 0, seen = 0, stalls = 0;
            float began = 0f, lost = 0f, health = p.Health, sweep = 0f, firstUp = -1f, idle = 0f;
            while (game.State != GameState.Victory && game.State != GameState.Defeat)
            {
                trailerFrame++;
                if (Mathf.Approximately(Time.timeScale, 1f)) Time.timeScale = speed;   // never over a skill's slow motion
                if (game.State == GameState.Wave && game.WaveIndex != wave)
                {
                    wave = game.WaveIndex;
                    trailerWave = trailerFrame;
                    began = Time.time;
                    level = game.Level;
                    kills = game.kills;
                    downs = stalls = 0;
                    lost = 0f;
                    firstUp = -1f;
                }
                // nothing killed for half a minute: what is alive is out of the driver's reach (a deck, a roof, a drone
                // overhead) and may be holding the doors shut on the rest. It is named, removed and counted, or the wave
                // would never end.
                if (game.State == GameState.Wave && game.kills == seen) idle += Time.deltaTime;
                else idle = 0f;
                seen = game.kills;
                if (idle > 30f)
                {
                    idle = 0f;
                    stalls++;
                    var left = game.Alive.Where(e => e != null && !e.IsDead).ToArray();
                    Log($"balance stall wave={wave + 1} at={Time.time - began:F0}s left={left.Length} " + string.Join(" ", left.GroupBy(e => e.Kind).Select(g => g.Key + "x" + g.Count())));
                    foreach (var e in left) e.TakeDamage(99999f, e.AimPoint, Vector3.up, true, false);
                }
                if (firstUp < 0f && game.Level > level) firstUp = Time.time - began;
                lost += Mathf.Max(0f, health - p.Health);
                if (p.Health <= 1.5f) { downs++; allDowns++; p.Heal(p.MaxHealth); }
                health = p.Health;
                if (game.Core.Health < game.Core.MaxHealth * 0.3f) game.Core.Repair(0.5f);
                sweep -= Time.deltaTime;
                if (sweep <= 0f) { sweep = 4f; NOPickup.VacuumAll(); }
                if (wave > logged && game.State != GameState.Wave) { logged = wave; BalanceLine(game, wave, began, level, kills, lost, downs, firstUp, stalls); }
                yield return null;
            }
            if (wave > logged) BalanceLine(game, wave, began, level, kills, lost, downs, firstUp, stalls);
            Log($"balance end state={game.State} waves={wave + 1} level={game.Level} downs={allDowns} time={game.playTime:F0}s");
            Time.timeScale = 1f;
            // OnGameEnded finishes the run from here
        }

        void BalanceLine(NOGame game, int wave, float began, int levelWas, int killsWas, float lost, int downs, float firstUp, int stalls)
        {
            var p = game.Player;
            var sb = new System.Text.StringBuilder();
            var top = NODamage.Top(5, out float total);
            foreach (var kv in top) sb.Append(' ').Append(kv.Key).Append('=').Append((kv.Value / Mathf.Max(1f, total) * 100f).ToString("F0")).Append('%');
            Log($"balance wave={wave + 1} hp={game.CurrentWave.healthScale:F2} seconds={Time.time - began:F0} level={levelWas}>{game.Level} firstUp={firstUp:F0}s kills={game.kills - killsWas}"
                + $" lost={lost:F0}/{p.MaxHealth:F0} downs={downs} stalls={stalls} weapon=Lv{p.Weapons.WeaponLevel} skills={NOPerks.SkillsOwned} tomes={NOPerks.TomesOwned} dmgMult={p.Stats.damageMult:F2} | dmg{sb}");
        }
    }
}
