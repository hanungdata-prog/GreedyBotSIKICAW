using System;
using System.Drawing;
using Robocode.TankRoyale.BotApi;
using Robocode.TankRoyale.BotApi.Events;
public class SiAyam : Bot
{
    private const double IdealDistance = 300;
    private const double FirePower = 1.5;
    private const int TargetMemoryTurns = 30;
    private EnemyInfo? lastEnemy;
    private int radarDirection = 1;
    private int side = 1;
    static void Main(string[] args) => new SiAyam().Start();
    private SiAyam() : base(BotInfo.FromFile("SiAyam.json")) { }
    public override void Run()
    {
        BodyColor = Color.FromArgb(245, 176, 35);
        TurretColor = Color.FromArgb(220, 55, 36);
        RadarColor = Color.FromArgb(255, 235, 130);
        BulletColor = Color.FromArgb(255, 95, 45);
        AdjustGunForBodyTurn = true;
        AdjustRadarForBodyTurn = true;
        AdjustRadarForGunTurn = true;
        MaxSpeed = 8;
        while (IsRunning)
        {
            if (TurnNumber % 25 == 0)
            {
                side *= -1;
            }
            var target = CurrentTarget();
            if (target is null)
            {
                SetTurnLeft(12 * side);
                SetForward(130);
                SweepRadar();
            }
            else
            {
                var bestMove = ChooseBestMovementByScore(target);
                DriveTo(bestMove.X, bestMove.Y);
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
            lastEnemy = new EnemyInfo(e.X, e.Y, e.TurnNumber);
        }
    }
    private EnemyInfo? CurrentTarget() =>
        lastEnemy is not null && TurnNumber - lastEnemy.LastSeenTurn <= TargetMemoryTurns ? lastEnemy : null;
    private MovementCandidate ChooseBestMovementByScore(EnemyInfo enemy)
    {
        var candidates = new[]
        {
            BuildCandidate(Direction, 150),
            BuildCandidate(Direction + 180, 150),
            BuildCandidate(Direction + 55 * side, 150),
            BuildCandidate(Direction - 55 * side, 150)
        };
        var best = candidates[0];
        var bestScore = double.NegativeInfinity;
        foreach (var candidate in candidates)
        {
            var score = MovementScore(candidate, enemy);
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }
        return best;
    }

    // Greedy by Movement Score: score = idealDistanceScore + wallScore.
    private double MovementScore(MovementCandidate candidate, EnemyInfo enemy)
    {
        var distanceToEnemy = Distance(candidate.X, candidate.Y, enemy.X, enemy.Y);
        var idealDistanceScore = 1000 - Math.Abs(distanceToEnemy - IdealDistance);
        var wallScore = MinimumWallDistance(candidate.X, candidate.Y);
        return idealDistanceScore + wallScore;
    }

    private MovementCandidate BuildCandidate(double heading, double distance)
    {
        var radians = heading * Math.PI / 180.0;
        var x = Math.Clamp(X + Math.Cos(radians) * distance, 36, ArenaWidth - 36);
        var y = Math.Clamp(Y + Math.Sin(radians) * distance, 36, ArenaHeight - 36);
        return new MovementCandidate(x, y);
    }

    private void DriveTo(double x, double y)
    {
        var bearing = BearingTo(x, y);
        var distance = DistanceTo(x, y);
        if (Math.Abs(bearing) > 90)
        {
            bearing = NormalizeRelativeAngle(bearing + (bearing > 0 ? -180 : 180));
            distance = -distance;
        }
        SetTurnLeft(bearing);
        SetForward(distance);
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

    private double MinimumWallDistance(double x, double y) =>
        Math.Min(Math.Min(x, ArenaWidth - x), Math.Min(y, ArenaHeight - y));

    private static double Distance(double fromX, double fromY, double toX, double toY)
    {
        var dx = toX - fromX; var dy = toY - fromY;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private sealed record EnemyInfo(double X, double Y, int LastSeenTurn);
    private sealed record MovementCandidate(double X, double Y);
}
