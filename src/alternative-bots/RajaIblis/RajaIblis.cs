using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Robocode.TankRoyale.BotApi;
using Robocode.TankRoyale.BotApi.Events;
public class RajaIblis : Bot
{
    private const double FirePower = 2.0;
    private const int TargetMemoryTurns = 35;

    private readonly Dictionary<int, EnemyInfo> enemies = new();
    private int moveDirection = 1;
    private int radarDirection = 1;

    static void Main(string[] args) => new RajaIblis().Start();

    private RajaIblis() : base(BotInfo.FromFile("RajaIblis.json")) { }

    public override void Run()
    {
        BodyColor = Color.FromArgb(20, 18, 24);
        TurretColor = Color.FromArgb(95, 17, 28);
        RadarColor = Color.FromArgb(210, 42, 36);
        BulletColor = Color.FromArgb(255, 130, 80);

        AdjustGunForBodyTurn = true;
        AdjustRadarForBodyTurn = true;
        AdjustRadarForGunTurn = true;
        MaxSpeed = 7;

        while (IsRunning)
        {
            RemoveOldEnemies();
            var target = ChooseTargetByGreedyScore();

            SimpleMovement();
            if (target is null)
            {
                SweepRadar();
            }
            else
            {
                AimAndFire(target);
                LockRadar(target);
            }

            Go();
        }
    }

    public override void OnScannedBot(ScannedBotEvent e)
    {
        if (!IsTeammate(e.ScannedBotId))
        {
            enemies[e.ScannedBotId] = new EnemyInfo(e.ScannedBotId, e.X, e.Y, e.Energy, e.TurnNumber);
        }
    }

    public override void OnBotDeath(BotDeathEvent e) => enemies.Remove(e.VictimId);

    public override void OnHitByBullet(HitByBulletEvent e) => moveDirection *= -1;

    public override void OnHitWall(HitWallEvent e)
    {
        moveDirection *= -1;
        SetForward(-120);
        SetTurnLeft(BearingTo(ArenaWidth / 2.0, ArenaHeight / 2.0));
    }

    public override void OnHitBot(HitBotEvent e) => SetForward(-90 * (moveDirection *= -1));

    private EnemyInfo? ChooseTargetByGreedyScore()
    {
        EnemyInfo? bestTarget = null;
        var bestScore = double.NegativeInfinity;

        foreach (var enemy in enemies.Values)
        {
            var score = TargetScore(enemy);
            if (score > bestScore)
            {
                bestScore = score;
                bestTarget = enemy;
            }
        }

        return bestTarget;
    }

    // Greedy by Target Score: score = closeness + weakness.
    private double TargetScore(EnemyInfo enemy)
    {
        var distance = DistanceTo(enemy.X, enemy.Y);
        var closeness = 1000 / (distance + 1);
        var weakness = 100 - enemy.Energy;
        return closeness + weakness;
    }

    private void SimpleMovement()
    {
        if (TurnNumber % 30 == 0)
        {
            moveDirection *= -1;
        }

        SetTurnLeft(8 * moveDirection);
        SetForward(140 * moveDirection);
    }

    private void AimAndFire(EnemyInfo target)
    {
        var gunTurn = GunBearingTo(target.X, target.Y);
        SetTurnGunLeft(gunTurn);

        if (GunHeat == 0 && Math.Abs(gunTurn) < 8 && Energy > FirePower + 0.1)
        {
            SetFire(FirePower);
        }
    }

    private void LockRadar(EnemyInfo target)
    {
        var radarTurn = RadarBearingTo(target.X, target.Y);
        var overshoot = radarTurn >= 0 ? 20 : -20;
        SetTurnRadarLeft(radarTurn + overshoot);
    }

    private void SweepRadar()
    {
        if (Math.Abs(RadarTurnRemaining) < 0.001)
        {
            radarDirection *= -1;
            SetTurnRadarLeft(360 * radarDirection);
        }
    }

    private void RemoveOldEnemies()
    {
        foreach (var id in enemies
            .Where(item => TurnNumber - item.Value.LastSeenTurn > TargetMemoryTurns)
            .Select(item => item.Key).ToList())
        {
            enemies.Remove(id);
        }
    }

    private sealed record EnemyInfo(int Id, double X, double Y, double Energy, int LastSeenTurn);
}
