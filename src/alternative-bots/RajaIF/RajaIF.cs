using System;
using System.Drawing;
using Robocode.TankRoyale.BotApi;
using Robocode.TankRoyale.BotApi.Events;

public class RajaIF : Bot
{
    private const int TargetMemoryTurns = 30;
    private EnemyInfo? lastEnemy;
    private int moveDirection = 1;
    private int radarDirection = 1;

    static void Main(string[] args) => new RajaIF().Start();

    private RajaIF() : base(BotInfo.FromFile("RajaIF.json")) { }

    public override void Run()
    {
        BodyColor = Color.FromArgb(32, 32, 40);
        TurretColor = Color.FromArgb(80, 120, 220);
        RadarColor = Color.FromArgb(150, 210, 255);
        BulletColor = Color.FromArgb(255, 245, 120);

        AdjustGunForBodyTurn = true;
        AdjustRadarForBodyTurn = true;
        AdjustRadarForGunTurn = true;
        MaxSpeed = 6.5;

        while (IsRunning)
        {
            SimpleMovement();
            var target = CurrentTarget();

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
            lastEnemy = new EnemyInfo(e.X, e.Y, e.Energy, e.TurnNumber);
        }
    }

    public override void OnHitByBullet(HitByBulletEvent e) => moveDirection *= -1;

    public override void OnHitWall(HitWallEvent e)
    {
        moveDirection *= -1;
        SetForward(-120);
        SetTurnLeft(BearingTo(ArenaWidth / 2.0, ArenaHeight / 2.0));
    }

    private EnemyInfo? CurrentTarget() =>
        lastEnemy is not null && TurnNumber - lastEnemy.LastSeenTurn <= TargetMemoryTurns ? lastEnemy : null;

    private void SimpleMovement()
    {
        if (TurnNumber % 35 == 0)
        {
            moveDirection *= -1;
        }

        SetTurnLeft(7 * moveDirection);
        SetForward(130 * moveDirection);
    }

    private void AimAndFire(EnemyInfo target)
    {
        var gunTurn = GunBearingTo(target.X, target.Y);
        SetTurnGunLeft(gunTurn);

        if (GunHeat == 0 && Math.Abs(gunTurn) < 8)
        {
            var distance = DistanceTo(target.X, target.Y);
            var firePower = ChooseFirePowerByScore(distance);
            if (firePower > 0 && Energy > firePower + 0.1)
            {
                SetFire(firePower);
            }
        }
    }

    private double ChooseFirePowerByScore(double distance)
    {
        var powers = new[] { 0.8, 1.3, 1.9, 2.5, 3.0 };
        var bestPower = 0.0;
        var bestScore = double.NegativeInfinity;

        foreach (var power in powers)
        {
            if (Energy < 20 && power > 1.5 || Energy < power + 0.1)
            {
                continue;
            }

            // Greedy by Fire Power Score: pilih power dengan score tertinggi.
            var hitChance = 1 / (1 + distance / 400);
            var damage = power * 4;
            var energyPenalty = power;
            var score = damage * hitChance - energyPenalty;

            if (score > bestScore)
            {
                bestScore = score;
                bestPower = power;
            }
        }

        return bestPower;
    }

    private void LockRadar(EnemyInfo target)
    {
        var radarTurn = RadarBearingTo(target.X, target.Y);
        SetTurnRadarLeft(radarTurn + (radarTurn >= 0 ? 20 : -20));
    }

    private void SweepRadar()
    {
        if (Math.Abs(RadarTurnRemaining) < 0.001)
        {
            radarDirection *= -1;
            SetTurnRadarLeft(360 * radarDirection);
        }
    }

    private sealed record EnemyInfo(double X, double Y, double Energy, int LastSeenTurn);
}
