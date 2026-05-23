using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Robocode.TankRoyale.BotApi;
using Robocode.TankRoyale.BotApi.Events;

public class SiKicaw : Bot
{
    //  CONSTANTS
    private const int GfBins = 47;
    private const int GfSegments = 4;
    private const int NumCandidates = 48;
    private const double WallMargin = 62;
    private const double HardWall = 36;
    private const int FreshTurns = 14;
    private const int ForgetTurns = 42;
    private const double GangDetectionRadius = 380;
    private const double PreferredDuelDist = 300;
    private const int MinTargetStickTurns = 8;
    private const double TargetSwitchMargin = 0.18;
    private const double CollisionAvoidDistance = 125;
    private const int WarCandidates = 16;
    private const double WarMoveRadius = 160;
    private const double WarWallMargin = 70;

    //  STATE
    private readonly Random rng = new();
    private readonly Dictionary<int, EnemyData> enemies = new();
    private readonly List<EnemyWave> waves = new();
    private readonly List<GfWave> gfWaves = new();
    private readonly int[,] gfBins = new int[GfSegments, GfBins];

    private int moveDir = 1;
    private int lastFlipTurn = -999;
    private int strafeTicks;
    private int nextReverse = 10;
    private int targetId = -1;
    private int radarDir = 1;
    private int lastTargetSwitchTurn = -999;
    private int collisionEscapeTicks = 0;
    private int lastObservedTurn = -1;

    // Duel radar
    private bool fullScanMode = false;
    private int fullScanStartTurn = -999;
    private const int FullScanTimeout = 12;

    // Keroyok
    private bool isGangedUp = false;
    private int weakestNearbyId = -1;

    //  [AIRAN] PERSONALITY LAYER — Duel-only micro-chaos
    private int wiggleCounter = 0;
    private int brakeTimer = 0;
    private int microReverseTicks = 0;
    private int fakeStrafeTicks = 0;
    private bool delayReverse = false;

    //  MODE
    private enum CombatMode { Duel, War }
    private CombatMode currentMode = CombatMode.Duel;

    private CombatMode DetermineMode()
    {
        var activeCount = enemies.Values
            .Count(e => IsFresh(e, FreshTurns));
        return activeCount >= 2 ? CombatMode.War : CombatMode.Duel;
    }

    //  BOOTSTRAP
    public static void Main(string[] args) => new SiKicaw().Start();
    private SiKicaw() : base(BotInfo.FromFile("SIKICAW.json")) { }

    public override void Run()
    {
        AdjustGunForBodyTurn = true;
        AdjustRadarForBodyTurn = true;
        AdjustRadarForGunTurn = true;

        BodyColor = Color.Black;
        TurretColor = Color.DarkRed;
        RadarColor = Color.OrangeRed;
        BulletColor = Color.Gold;
        ScanColor = Color.Red;

        nextReverse = 7 + rng.Next(6);
        BeginFullScan();

        while (IsRunning)
        {
            ResetRoundStateIfNeeded();
            Cleanup();
            UpdateGfWaves();

            currentMode = DetermineMode();
            DetectGangUp();

            // [AIRAN] Reset MaxSpeed default each tick
            // DoDuelMovement will lower it when braking
            MaxSpeed = 8.0;

            var target = SelectTarget();

            if (target != null)
            {
                DoRadar(target);
                DoMovement(target);
                DoTargeting(target);
            }
            else
            {
                DoSearchRadar();
                SetTurnLeft(12 * moveDir);
                SetForward(120);
            }

            Go();
        }
    }

    //  KEROYOK DETECTION
    private void DetectGangUp()
    {
        var nearby = enemies.Values
            .Where(e => IsFresh(e, FreshTurns)
                     && Dist(X, Y, e.X, e.Y) < GangDetectionRadius)
            .ToList();

        isGangedUp = nearby.Count >= 2;

        if (isGangedUp)
        {
            var weakest = nearby.OrderBy(e => e.Energy).FirstOrDefault();
            weakestNearbyId = weakest?.Id ?? -1;
        }
        else weakestNearbyId = -1;
    }

    //  EVENTS
    public override void OnScannedBot(ScannedBotEvent e)
    {
        enemies.TryGetValue(e.ScannedBotId, out var prev);

        if (prev != null)
        {
            var drop = prev.Energy - e.Energy;
            if (drop >= 0.1 && drop <= 3.0)
            {
                waves.Add(new EnemyWave
                {
                    SourceId = e.ScannedBotId,
                    X = prev.X,
                    Y = prev.Y,
                    Speed = BulletSpeed(drop),
                    Bearing = AbsBearing(prev.X, prev.Y, X, Y),
                    FireTurn = TurnNumber
                });
            }
        }

        var scanned = EnemyData.FromScan(e, prev);
        enemies[e.ScannedBotId] = scanned;

        QuickLockScannedTarget(scanned);
    }

    public override void OnHitByBullet(HitByBulletEvent e)
    {
        moveDir *= -1;
        lastFlipTurn = TurnNumber;
        strafeTicks = 0;
        nextReverse = currentMode == CombatMode.War ? 5 + rng.Next(4) : 4 + rng.Next(4);

        // [AIRAN] Micro-chaos reaction on hit
        if (currentMode == CombatMode.Duel)
        {
            if (rng.NextDouble() < 0.45)
                brakeTimer = 2; // brief stutter after being hit

            if (rng.NextDouble() < 0.30)
            {
                moveDir *= -1; // double-flip: stays same dir, triggers micro-reverse
                microReverseTicks = 2;
            }
        }

        if (currentMode == CombatMode.Duel)
        {
            fullScanMode = true;
            fullScanStartTurn = TurnNumber;
        }
    }

    public override void OnBulletHitWall(BulletHitWallEvent e)
    {
        if (currentMode == CombatMode.Duel)
        {
            fullScanMode = true;
            fullScanStartTurn = TurnNumber;
        }
    }

    public override void OnBulletHit(BulletHitBotEvent e)
    {
        if (currentMode == CombatMode.Duel) Rescan();
    }

    public override void OnHitWall(HitWallEvent e)
    {
        moveDir *= -1;
        lastFlipTurn = TurnNumber;
        strafeTicks = 0;
        collisionEscapeTicks = 8;
    }

    public override void OnHitBot(HitBotEvent e)
    {
        moveDir *= -1;
        lastFlipTurn = TurnNumber;
        strafeTicks = 0;
        collisionEscapeTicks = 10;
        if (currentMode == CombatMode.War)
        {
            if (GunHeat == 0 && Energy > 3) SetFire(3.0);
            SetForward(100 * moveDir);
        }
    }

    public override void OnBotDeath(BotDeathEvent e)
    {
        enemies.Remove(e.VictimId);
        if (e.VictimId == targetId) targetId = -1;
        if (e.VictimId == weakestNearbyId) weakestNearbyId = -1;
        waves.RemoveAll(w => w.SourceId == e.VictimId);
        gfWaves.RemoveAll(w => w.TargetId == e.VictimId);
    }

    //  TARGET SELECTION (unchanged)
    private EnemyData SelectTarget()
    {
        EnemyData best = null;
        var bestScore = double.NegativeInfinity;
        EnemyData current = null;
        var currentScore = double.NegativeInfinity;

        foreach (var e in enemies.Values)
        {
            if (!IsFresh(e, FreshTurns)) continue;

            var score = currentMode == CombatMode.War
                ? WarTargetScore(e)
                : DuelTargetScore(e);

            if (score > bestScore) { bestScore = score; best = e; }
            if (e.Id == targetId) { current = e; currentScore = score; }
        }

        if (best == null)
        {
            targetId = -1;
            return null;
        }

        var canSwitch = TurnNumber - lastTargetSwitchTurn >= MinTargetStickTurns;
        if (current != null && (!canSwitch || bestScore < currentScore + TargetSwitchMargin))
            return current;

        if (targetId != best.Id)
            lastTargetSwitchTurn = TurnNumber;

        targetId = best.Id;
        return best;
    }

    private double DuelTargetScore(EnemyData e)
    {
        var dist = DistanceTo(e.X, e.Y);
        var closeness = 1.0 - Math.Min(dist / 550.0, 1.0);
        var weakness = 1.0 - Math.Min(e.Energy / 70.0, 1.0);
        var slowness = 1.0 - Math.Abs(e.Speed) / 8.0;
        var dataQ = Math.Min(e.ScanCount / 8.0, 1.0);
        var lockBonus = e.Id == targetId ? 0.12 : 0;
        return 0.28 * closeness + 0.26 * weakness + 0.16 * slowness + 0.22 * dataQ + lockBonus;
    }

    private double WarTargetScore(EnemyData e)
    {
        var dist = DistanceTo(e.X, e.Y);

        var closeness = 1.0 - Math.Min(dist / 550.0, 1.0);
        var weakness = 1.0 - Math.Min(e.Energy / 70.0, 1.0);
        var slowness = 1.0 - Math.Abs(e.Speed) / 8.0;
        var dataQ = Math.Min(e.ScanCount / 8.0, 1.0);
        var baseScore = 0.30 * closeness + 0.25 * weakness + 0.20 * slowness + 0.25 * dataQ;

        var finisher = 0.0;
        if (e.Energy <= 10) finisher = 0.55;
        else if (e.Energy <= 20) finisher = 0.35;
        else if (e.Energy <= 35) finisher = 0.15;

        var recoveryBonus = 0.0;
        if (isGangedUp && e.Id == weakestNearbyId)
        {
            recoveryBonus = 0.50;
            finisher *= 1.5;
        }

        var farPenalty = dist > 500 ? -0.20 : 0;

        return baseScore + finisher + recoveryBonus + farPenalty;
    }

    //  RADAR
    private void DoRadar(EnemyData target)
    {
        if (currentMode == CombatMode.War)
        {
            SetTurnRadarLeft(45);
            return;
        }

        if (fullScanMode)
        {
            if (TurnNumber - fullScanStartTurn >= FullScanTimeout)
                fullScanMode = false;
            else
            {
                DoSearchRadar();
                return;
            }
        }

        var age = TurnNumber - target.LastSeenTurn;
        if (age <= 5)
        {
            var bearing = RadarBearingTo(target.X, target.Y);
            var turn = bearing * 2.0;
            if (Math.Abs(turn) < 3) turn = 3 * Math.Sign(turn == 0 ? 1 : turn);
            SetTurnRadarLeft(turn);
            if (Math.Abs(bearing) < 0.6) Rescan();
        }
        else
        {
            DoSearchRadar();
        }
    }

    private void BeginFullScan()
    {
        fullScanMode = true;
        fullScanStartTurn = TurnNumber;
        DoSearchRadar();
    }

    private void DoSearchRadar()
    {
        SetTurnRadarLeft(360 * radarDir);
    }

    private void QuickLockScannedTarget(EnemyData scanned)
    {
        if (currentMode == CombatMode.War)
            return;

        var scannedScore = currentMode == CombatMode.War
            ? WarTargetScore(scanned)
            : DuelTargetScore(scanned);

        EnemyData current = null;
        var hasCurrent = targetId >= 0
            && enemies.TryGetValue(targetId, out current)
            && IsFresh(current, FreshTurns);
        var currentScore = hasCurrent
            ? (currentMode == CombatMode.War ? WarTargetScore(current) : DuelTargetScore(current))
            : double.NegativeInfinity;

        var firstLock = !hasCurrent;
        var canSwitch = TurnNumber - lastTargetSwitchTurn >= MinTargetStickTurns;
        var shouldLock = firstLock || scanned.Id == targetId || (canSwitch && scannedScore > currentScore + TargetSwitchMargin);

        if (!shouldLock) return;

        if (targetId != scanned.Id)
            lastTargetSwitchTurn = TurnNumber;

        targetId = scanned.Id;
        fullScanMode = false;

        var radarBearing = RadarBearingTo(scanned.X, scanned.Y);
        SetTurnRadarLeft(ClampRadarTurn(radarBearing * 2.4));

        var gunBearing = GunBearingTo(scanned.X, scanned.Y);
        SetTurnGunLeft(gunBearing);

        if (TurnNumber - scanned.LastSeenTurn <= 1 && Math.Abs(gunBearing) < 6 && GunHeat == 0 && Energy > 1.2)
            SetFire(Math.Min(2.2, Math.Max(0.5, Energy - 0.2)));
    }

    private static double ClampRadarTurn(double turn)
    {
        if (Math.Abs(turn) < 3)
            return 3 * Math.Sign(turn == 0 ? 1 : turn);
        return Clamp(turn, -360, 360);
    }

    //  MOVEMENT — dispatch + war/duel split
    private void DoMovement(EnemyData target)
    {
        var active = enemies.Values
            .Where(e => IsFresh(e, 20)).ToList();

        if (active.Count == 0)
        {
            SetTurnLeft(12 * moveDir);
            SetForward(120);
            return;
        }

        if (TryEscapeCollision(active))
            return;

        if (currentMode == CombatMode.War)
        {
            strafeTicks++;
            if (strafeTicks >= nextReverse)
            {
                moveDir *= -1;
                strafeTicks = 0;
                nextReverse = 6 + rng.Next(7);
            }
            DoWarMovement(target, active);
        }
        else
        {
            // Duel: Airan personality layer handles reverse logic
            DoDuelMovement(target, active);
        }
    }

    private bool TryEscapeCollision(List<EnemyData> active)
    {
        var nearest = active.OrderBy(e => Dist(X, Y, e.X, e.Y)).FirstOrDefault();
        if (nearest == null) return false;

        var dist = Dist(X, Y, nearest.X, nearest.Y);
        if (dist > CollisionAvoidDistance && collisionEscapeTicks <= 0)
            return false;

        if (collisionEscapeTicks > 0)
            collisionEscapeTicks--;

        MaxSpeed = 8.0;
        var escapeAngle = WallSmooth(AbsBearing(nearest.X, nearest.Y, X, Y) + moveDir * 22);
        var moveDistance = dist < 95 ? 190 : 150;
        var tx = X + Math.Cos(ToRad(escapeAngle)) * moveDistance;
        var ty = Y + Math.Sin(ToRad(escapeAngle)) * moveDistance;
        var bearing = BearingTo(tx, ty);

        if (Math.Abs(bearing) < 90)
        {
            SetTurnLeft(bearing);
            SetForward(moveDistance);
        }
        else
        {
            SetTurnLeft(NormRel(bearing + 180));
            SetBack(moveDistance);
        }

        return true;
    }

    //  WAR MOVEMENT - SiKicaw smart evasion
    private void DoWarMovement(EnemyData target, List<EnemyData> active)
    {
        var nearby = active.Where(e => Dist(X, Y, e.X, e.Y) < GangDetectionRadius).ToList();
        double cmX = 0, cmY = 0;
        double fleeAngle = Direction;

        if (nearby.Count >= 2)
        {
            cmX = nearby.Average(e => e.X);
            cmY = nearby.Average(e => e.Y);
            fleeAngle = AbsBearing(cmX, cmY, X, Y);
        }

        var surfWave = waves
            .Select(w => new
            {
                Wave = w,
                Ticks = (Dist(X, Y, w.X, w.Y)
                         - w.Speed * (TurnNumber - w.FireTurn)) / w.Speed
            })
            .Where(x => x.Ticks > 0 && x.Ticks < 16)
            .OrderBy(x => x.Ticks)
            .FirstOrDefault()?.Wave;

        var nearest = active.OrderBy(e => Dist(X, Y, e.X, e.Y)).First();
        var nearBearing = AbsBearing(X, Y, nearest.X, nearest.Y);
        var antiGravAngle = CalcAntiGravityAngle(active);

        double bestRisk = double.MaxValue;
        double bestAngle = Direction;

        for (var i = 0; i < NumCandidates; i++)
        {
            double angle;
            double radius = 110 + rng.NextDouble() * 90;

            if (i < 12)
            {
                var side = i < 6 ? 1 : -1;
                var idx = i % 6;
                angle = nearBearing + 90 * side + (idx - 3) * 14 + rng.NextDouble() * 6;
            }
            else if (i < 20)
            {
                if (surfWave != null)
                {
                    var side = i % 2 == 0 ? 1 : -1;
                    var idx = (i - 12) / 2;
                    angle = surfWave.Bearing + 90 * side + (idx - 2) * 16 + rng.NextDouble() * 8;
                }
                else
                {
                    var side = i % 2 == 0 ? 1 : -1;
                    angle = nearBearing + 75 * side + (i - 12) * 10 + rng.NextDouble() * 10;
                }
            }
            else if (i < 28)
            {
                if (nearby.Count >= 2)
                {
                    var idx = i - 20;
                    var spread = (idx - 4) * 12 + rng.NextDouble() * 8;
                    angle = fleeAngle + spread;
                }
                else
                {
                    var idx = i - 20;
                    var spread = (idx - 4) * 14 + rng.NextDouble() * 10;
                    angle = antiGravAngle + spread;
                }
            }
            else if (i < 36)
            {
                var idx2 = i - 28;
                angle = antiGravAngle + (idx2 - 4) * 15 + rng.NextDouble() * 10;
            }
            else
            {
                angle = (360.0 / 12) * (i - 36) + rng.NextDouble() * 15;
            }

            angle = WallSmooth(angle);
            var rad = ToRad(angle);
            var cx = X + radius * Math.Cos(rad);
            var cy = Y + radius * Math.Sin(rad);

            if (cx < HardWall || cx > ArenaWidth - HardWall ||
                cy < HardWall || cy > ArenaHeight - HardWall)
                continue;

            var risk = CalcWarRisk(cx, cy, active, target, cmX, cmY);
            if (risk < bestRisk) { bestRisk = risk; bestAngle = angle; }
        }

        var moveSpeed = isGangedUp ? 160 : 140;
        var moveRad = ToRad(bestAngle);
        var tx = X + moveSpeed * Math.Cos(moveRad);
        var ty = Y + moveSpeed * Math.Sin(moveRad);

        var bearing = BearingTo(tx, ty);
        if (Math.Abs(bearing) < 90)
        { SetTurnLeft(bearing); SetForward(moveSpeed); }
        else
        { SetTurnLeft(NormRel(bearing + 180)); SetBack(moveSpeed); }
    }

    private double CalcAntiGravityAngle(List<EnemyData> active)
    {
        var sumX = 0.0;
        var sumY = 0.0;
        foreach (var enemy in active)
        {
            var d = Dist(X, Y, enemy.X, enemy.Y);
            var w = 1.0 / (d + 1);
            var fleeAngle = AbsBearing(enemy.X, enemy.Y, X, Y);
            sumX += Math.Cos(ToRad(fleeAngle)) * w;
            sumY += Math.Sin(ToRad(fleeAngle)) * w;
        }
        var result = Math.Atan2(sumY, sumX) * 180.0 / Math.PI;
        if (result < 0) result += 360;
        return result;
    }

    private double CalcWarRisk(double cx, double cy,
                               List<EnemyData> active, EnemyData target,
                               double cmX, double cmY)
    {
        var risk = 0.0;

        risk += WaveDanger(cx, cy) * 180;

        foreach (var enemy in active)
        {
            var dist = Math.Max(Dist(cx, cy, enemy.X, enemy.Y), 30);
            var threat = 1.0 / (dist * dist);
            var eFactor = 0.5 + enemy.Energy / 120.0;

            var approach = Math.Atan2(cy - enemy.Y, cx - enemy.X) * 180.0 / Math.PI;
            var hDelta = Math.Abs(NormRel(enemy.Direction - approach));
            var rushMult = (hDelta < 60 && enemy.Speed > 2) ? 1.8 : 1.0;

            risk += threat * eFactor * rushMult * 140000;
            risk += ContactRisk(dist);
        }

        if (cmX > 0 && cmY > 0)
        {
            var distToCrowd = Dist(cx, cy, cmX, cmY);
            risk += 160000 / (distToCrowd * distToCrowd + 1);
            if (distToCrowd > 300) risk -= 70;
            if (distToCrowd > 450) risk -= 50;
        }

        var near = active.OrderBy(e => Dist(cx, cy, e.X, e.Y)).First();
        var a2c = Math.Atan2(cy - Y, cx - X) * 180.0 / Math.PI;
        var a2e = Math.Atan2(near.Y - Y, near.X - X) * 180.0 / Math.PI;
        var perp = Math.Abs(NormRel(a2c - a2e));
        risk -= Math.Sin(perp * Math.PI / 180.0) * 100.0;

        var targetDist = Dist(cx, cy, target.X, target.Y);
        if (targetDist < 160) risk += 260;
        if (targetDist < 250) risk += 80;

        if (isGangedUp)
        {
            var nearestDist = active.Min(e => Dist(cx, cy, e.X, e.Y));
            if (nearestDist < 200) risk += 160;
        }

        var wDist = Math.Min(Math.Min(cx, ArenaWidth - cx), Math.Min(cy, ArenaHeight - cy));
        if (wDist < WallMargin) risk += (WallMargin - wDist) * 9.0;

        var cDist = Math.Min(
            Math.Min(Dist(cx, cy, 0, 0), Dist(cx, cy, ArenaWidth, 0)),
            Math.Min(Dist(cx, cy, 0, ArenaHeight), Dist(cx, cy, ArenaWidth, ArenaHeight)));
        if (cDist < 180) risk += (180 - cDist) * 4.5;

        var span = EnemyAngleSpan(cx, cy);
        risk += span * 0.4;

        if (target.Energy < 20 && targetDist < 300) risk -= 60;

        return risk;
    }

    //  DUEL MOVEMENT — SiKicaw core + [AIRAN] personality layer
    private void DoDuelMovement(EnemyData target, List<EnemyData> active)
    {
        //  [AIRAN] Lightning: Micro-reverse 
        // Brief moveDir flip with cooldown — creates stutter movement
        if (microReverseTicks > 0)
        {
            microReverseTicks--;
        }
        else if (rng.NextDouble() < 0.04)
        {
            moveDir *= -1;
            microReverseTicks = 3; // cooldown before another micro-reverse
            strafeTicks = 0;
        }

        //  [AIRAN] Lightning: Delayed reverse 
        // 10% chance to skip a scheduled reverse → harder to predict
        strafeTicks++;
        if (strafeTicks >= nextReverse)
        {
            if (delayReverse)
            {
                delayReverse = false;
                nextReverse = strafeTicks + 3 + rng.Next(4);
            }
            else
            {
                moveDir *= -1;
                strafeTicks = 0;
                nextReverse = 6 + rng.Next(7);

                if (rng.NextDouble() < 0.10)
                    delayReverse = true;
            }
        }

        //  [AIRAN] Velocity modulation: brake timer 
        if (brakeTimer > 0)
        {
            brakeTimer--;
            MaxSpeed = 2.5; // slow down during brake
        }
        else
        {
            MaxSpeed = 8.0; // full speed
            // Random brake trigger — 6% chance per tick
            if (rng.NextDouble() < 0.06)
                brakeTimer = 3 + rng.Next(4); // brake for 3-6 ticks
        }

        //  [AIRAN] Fake strafe: trigger 
        if (fakeStrafeTicks > 0)
            fakeStrafeTicks--;
        if (fakeStrafeTicks <= 0 && rng.NextDouble() < 0.04)
            fakeStrafeTicks = 2;

        //  Candidate evaluation (SiKicaw core — UNCHANGED) 
        var targetBearing = AbsBearing(X, Y, target.X, target.Y);
        double bestRisk = double.MaxValue;
        double bestAngle = Direction;

        var surfWave = waves
            .Select(w => new
            {
                Wave = w,
                Ticks = (Dist(X, Y, w.X, w.Y)
                         - w.Speed * (TurnNumber - w.FireTurn)) / w.Speed
            })
            .Where(x => x.Ticks > 0 && x.Ticks < 16)
            .OrderBy(x => x.Ticks)
            .FirstOrDefault()?.Wave;

        for (var i = 0; i < NumCandidates; i++)
        {
            double angle;
            if (i < 20)
            {
                var side = i < 10 ? 1 : -1;
                var idx = i < 10 ? i : i - 10;
                angle = targetBearing + 90 * side + (idx - 5) * 12 + rng.NextDouble() * 6;
            }
            else if (i < 36 && surfWave != null)
            {
                var side = i % 2 == 0 ? 1 : -1;
                var idx = (i - 20) / 2;
                angle = surfWave.Bearing + 90 * side + (idx - 4) * 14 + rng.NextDouble() * 8;
            }
            else if (i < 36)
            {
                var side = i % 2 == 0 ? 1 : -1;
                angle = targetBearing + 80 * side + (i - 20) * 8 + rng.NextDouble() * 10;
            }
            else
            {
                angle = (360.0 / 12) * (i - 36) + rng.NextDouble() * 20;
            }

            angle = WallSmooth(angle);
            var radius = 110 + rng.NextDouble() * 90;
            var rad = ToRad(angle);
            var cx = X + radius * Math.Cos(rad);
            var cy = Y + radius * Math.Sin(rad);

            if (cx < HardWall || cx > ArenaWidth - HardWall ||
                cy < HardWall || cy > ArenaHeight - HardWall)
                continue;

            var risk = CalcDuelRisk(cx, cy, active, target);
            if (risk < bestRisk) { bestRisk = risk; bestAngle = angle; }
        }

        //  [AIRAN] Wiggle micro-movement injection 
        // Sinusoidal offset on chosen angle → orbit tidak steril
        wiggleCounter++;
        var wiggle = Math.Sin(wiggleCounter * 0.85) * 12;
        bestAngle += wiggle;

        //  [AIRAN] Fake strafe: shift toward enemy briefly 
        if (fakeStrafeTicks > 0)
        {
            var towardEnemy = AbsBearing(X, Y, target.X, target.Y);
            var offset = NormRel(towardEnemy - bestAngle);
            bestAngle += Math.Sign(offset == 0 ? 1 : offset) * 22;
        }

        // Re-smooth after wiggle + fake strafe injection
        bestAngle = WallSmooth(bestAngle);

        //  Execute movement 
        var moveSpeed = 140;

        // [AIRAN] Speed burst — 4% chance per tick
        if (rng.NextDouble() < 0.04)
            moveSpeed = 185;

        var moveRad = ToRad(bestAngle);
        var tx = X + moveSpeed * Math.Cos(moveRad);
        var ty = Y + moveSpeed * Math.Sin(moveRad);

        var bearing = BearingTo(tx, ty);
        if (Math.Abs(bearing) < 90)
        { SetTurnLeft(bearing); SetForward(moveSpeed); }
        else
        { SetTurnLeft(NormRel(bearing + 180)); SetBack(moveSpeed); }
    }

    private double CalcDuelRisk(double cx, double cy,
                                List<EnemyData> active, EnemyData target)
    {
        var risk = 0.0;

        foreach (var enemy in active)
        {
            var dist = Math.Max(Dist(cx, cy, enemy.X, enemy.Y), 30);
            var threat = 1.0 / (dist * dist);
            var eFactor = 0.5 + enemy.Energy / 150.0;

            var approach = Math.Atan2(cy - enemy.Y, cx - enemy.X) * 180.0 / Math.PI;
            var hDelta = Math.Abs(NormRel(enemy.Direction - approach));
            var rushMult = (hDelta < 60 && enemy.Speed > 2) ? 1.8 : 1.0;

            risk += threat * eFactor * rushMult * 130000;
            risk += ContactRisk(dist);
        }

        var wDist = Math.Min(Math.Min(cx, ArenaWidth - cx), Math.Min(cy, ArenaHeight - cy));
        if (wDist < WallMargin) risk += (WallMargin - wDist) * 9.0;

        var cDist = Math.Min(
            Math.Min(Dist(cx, cy, 0, 0), Dist(cx, cy, ArenaWidth, 0)),
            Math.Min(Dist(cx, cy, 0, ArenaHeight), Dist(cx, cy, ArenaWidth, ArenaHeight)));
        if (cDist < 180) risk += (180 - cDist) * 4.5;

        var a2c = Math.Atan2(cy - Y, cx - X) * 180.0 / Math.PI;
        var a2e = Math.Atan2(target.Y - Y, target.X - X) * 180.0 / Math.PI;
        var perp = Math.Abs(NormRel(a2c - a2e));
        risk -= Math.Sin(perp * Math.PI / 180.0) * 100.0;

        risk += WaveDanger(cx, cy) * 35;

        var targetDist = Dist(cx, cy, target.X, target.Y);
        if (targetDist < 140) risk += 220;
        if (targetDist > 500) risk += 90;
        risk -= Math.Max(0, 1.0 - Math.Abs(targetDist - PreferredDuelDist) / 250.0) * 20;

        return risk;
    }

    private double EnemyAngleSpan(double cx, double cy)
    {
        var angles = enemies.Values
            .Where(e => IsFresh(e, FreshTurns))
            .Select(e => AbsBearing(cx, cy, e.X, e.Y))
            .ToList();

        if (angles.Count < 2) return 0;
        angles.Sort();

        var maxGap = 0.0;
        for (var i = 1; i < angles.Count; i++)
            maxGap = Math.Max(maxGap, angles[i] - angles[i - 1]);
        maxGap = Math.Max(maxGap, 360 - angles.Last() + angles.First());

        return 360 - maxGap;
    }

    private double WaveDanger(double x, double y)
    {
        var danger = 0.0;
        foreach (var wave in waves)
        {
            var radius = wave.Speed * (TurnNumber - wave.FireTurn);
            var dist = Dist(x, y, wave.X, wave.Y);
            var diff = dist - radius;

            if (diff < -50 || diff > wave.Speed * 16) continue;

            var angleToPos = AbsBearing(wave.X, wave.Y, x, y);
            var spread = Math.Abs(NormRel(angleToPos - wave.Bearing));

            var directFactor = Math.Exp(-spread * spread / 2500.0);
            var proximity = Math.Max(0, 1.0 - Math.Max(0, diff) / (wave.Speed * 16));

            danger += directFactor * proximity * proximity;
        }
        return danger;
    }

    //  TARGETING — dispatch
    private static double ContactRisk(double distance)
    {
        if (distance < 85) return 12000;
        if (distance < 120) return 3000;
        if (distance < 170) return 700;
        return 0;
    }

    private void DoTargeting(EnemyData target)
    {
        if (currentMode == CombatMode.War)
            DoWarTargeting(target);
        else
            DoDuelTargeting(target);
    }

    //  [AIRAN] DUEL TARGETING — Firepower optimizer
    //  damage * hitChance - energyPenalty → pick best power
    private void DoWarBot6Targeting(EnemyData target)
    {
        var power = CalcWarBrutalPower(target);
        if (Energy <= power + 0.1) return;

        var bSpeed = BulletSpeed(power);
        var distance = DistanceTo(target.X, target.Y);
        var time = distance / bSpeed;

        var turnRateRad = ToRad(target.EstTurnRate);
        var headingRad = ToRad(target.Direction);
        var px = target.X;
        var py = target.Y;
        var simH = headingRad;

        for (var t = 0; t < (int)Math.Ceiling(time); t++)
        {
            px += target.Speed * Math.Cos(simH);
            py += target.Speed * Math.Sin(simH);
            simH += turnRateRad;
        }

        px = Clamp(px, 18, ArenaWidth - 18);
        py = Clamp(py, 18, ArenaHeight - 18);

        var aim = GunBearingTo(px, py);
        SetTurnGunLeft(aim);

        if (Math.Abs(aim) < 18 && GunHeat == 0 && Energy > power)
            SetFire(power);
    }

    private double CalcWarBrutalPower(EnemyData target)
    {
        var dist = DistanceTo(target.X, target.Y);
        if (Energy < 2) return 0.5;

        if (isGangedUp && target.Id == weakestNearbyId)
        {
            if (dist < 350) return 3.0;
            if (dist < 500) return 2.5;
            return 2.0;
        }

        if (dist < 100) return 3.0;
        if (dist < 220) return 3.0;
        if (dist < 350) return 2.5;
        if (dist < 500) return 2.0;
        return 1.5;
    }

    private void DoDuelTargeting(EnemyData target)
    {
        var useGf = ShouldUseGf(target);
        var fireOptions = new[] { 0.8, 1.3, 1.9, 2.5, 3.0 };
        var bestScore = double.NegativeInfinity;
        var bestPower = 1.5;
        var bestAimX = target.X;
        var bestAimY = target.Y;

        foreach (var power in fireOptions)
        {
            if (Energy <= power + 0.3) continue;

            var bSpeed = BulletSpeed(power);
            double px, py;

            if (useGf)
                (px, py) = GfPredict(target, bSpeed);
            else
                (px, py) = CircularPredict(target, bSpeed);

            px = Clamp(px, 18, ArenaWidth - 18);
            py = Clamp(py, 18, ArenaHeight - 18);

            var aimDist = Dist(X, Y, px, py);
            var gunOffset = Math.Abs(GunBearingTo(px, py));
            var hitChance = EstimateHitChance(aimDist, gunOffset, target.Speed);
            var damage = 4 * power + (power > 1 ? 2 * (power - 1) : 0);
            var energyPenalty = power * (Energy < 28 ? 1.6 : 1.1);
            var score = damage * hitChance - energyPenalty;

            if (score > bestScore)
            {
                bestScore = score;
                bestPower = power;
                bestAimX = px;
                bestAimY = py;
            }
        }

        // Finishing shot override — max power untuk kill
        if (target.Energy < 4 && Energy > 10)
            bestPower = 3.0;

        var aim = GunBearingTo(bestAimX, bestAimY);
        SetTurnGunLeft(aim);

        if (TurnNumber - target.LastSeenTurn > 2) return;
        if (fullScanMode) return;

        if (Math.Abs(aim) < 8 && GunHeat == 0 && Energy > bestPower + 0.1)
        {
            SetFire(bestPower);
            CreateGfWave(target, bestPower);
        }
    }

    //  [AIRAN] WAR TARGETING — Firepower optimizer (war variant)
    //  Same formula but lower energy penalty + war bonus for damage
    private void DoWarTargeting(EnemyData target)
    {
        var fireOptions = new[] { 1.0, 1.5, 2.0, 2.5, 3.0 };
        var bestScore = double.NegativeInfinity;
        var bestPower = 2.0;
        var bestAimX = target.X;
        var bestAimY = target.Y;

        foreach (var power in fireOptions)
        {
            if (Energy <= power + 0.3) continue;

            var bSpeed = BulletSpeed(power);
            double px, py;

            if (Math.Abs(target.EstTurnRate) > 1.0)
                (px, py) = CircularPredict(target, bSpeed);
            else
                (px, py) = LinearPredict(target, bSpeed);

            px = Clamp(px, 18, ArenaWidth - 18);
            py = Clamp(py, 18, ArenaHeight - 18);

            var aimDist = Dist(X, Y, px, py);
            var gunOffset = Math.Abs(GunBearingTo(px, py));
            var hitChance = EstimateHitChance(aimDist, gunOffset, target.Speed);
            var damage = 4 * power + (power > 1 ? 2 * (power - 1) : 0);
            // War: lower energy penalty — more aggressive
            var energyPenalty = power * (Energy < 28 ? 1.3 : 0.9);
            var score = damage * hitChance - energyPenalty;

            // War bonus: favor higher damage output
            score += power * 0.8;

            if (score > bestScore)
            {
                bestScore = score;
                bestPower = power;
                bestAimX = px;
                bestAimY = py;
            }
        }

        // Finishing shot override
        if (target.Energy < 8 && Energy > 5) bestPower = 3.0;

        // Recovery burst saat keroyok
        if (isGangedUp && target.Id == weakestNearbyId && Energy > 5)
            bestPower = Math.Max(bestPower, 2.5);

        var distance = DistanceTo(target.X, target.Y);
        var aim = GunBearingTo(bestAimX, bestAimY);
        SetTurnGunLeft(aim);

        var tolerance = distance < 200 ? 18
                      : distance < 400 ? 14
                      : 10;

        if (Math.Abs(aim) < tolerance && GunHeat == 0 && Energy > bestPower)
        {
            SetFire(bestPower);
        }
    }

    //  [AIRAN] HIT CHANCE ESTIMATOR
    //  damage * hitChance - energyPenalty scoring
    private static double EstimateHitChance(double distance, double gunOffset, double enemySpeed)
    {
        var dFactor = Math.Clamp(1.2 - distance / 620.0, 0.15, 1.0);
        var aFactor = Math.Clamp(1.0 - gunOffset / 42.0, 0.08, 1.0);
        var sFactor = Math.Clamp(1.0 - Math.Abs(enemySpeed) / 11.0, 0.25, 1.0);
        return Math.Clamp(dFactor * aFactor * sFactor, 0.05, 0.97);
    }

    //  PREDICTION (unchanged)
    private (double x, double y) CircularPredict(EnemyData e, double bSpeed)
    {
        var headingRad = ToRad(e.Direction);
        var turnRateRad = ToRad(e.EstTurnRate);
        var speed = e.Speed;
        var estTime = DistanceTo(e.X, e.Y) / bSpeed;

        for (var iter = 0; iter < 6; iter++)
        {
            var px = e.X;
            var py = e.Y;
            var simH = headingRad;
            var ticks = (int)Math.Ceiling(estTime);
            for (var t = 0; t < ticks; t++)
            {
                px += speed * Math.Cos(simH);
                py += speed * Math.Sin(simH);
                simH += turnRateRad;
            }
            px = Clamp(px, 18, ArenaWidth - 18);
            py = Clamp(py, 18, ArenaHeight - 18);
            var newTime = Dist(X, Y, px, py) / bSpeed;
            if (Math.Abs(newTime - estTime) < 0.5) break;
            estTime = newTime;
        }

        var fx = e.X; var fy = e.Y; var fH = headingRad;
        var finalTicks = (int)Math.Ceiling(estTime);
        for (var t = 0; t < finalTicks; t++)
        {
            fx += speed * Math.Cos(fH);
            fy += speed * Math.Sin(fH);
            fH += turnRateRad;
        }
        return (Clamp(fx, 18, ArenaWidth - 18), Clamp(fy, 18, ArenaHeight - 18));
    }

    private (double x, double y) LinearPredict(EnemyData e, double bSpeed)
    {
        var px = e.X;
        var py = e.Y;

        for (var i = 0; i < 4; i++)
        {
            var travelTime = Dist(X, Y, px, py) / bSpeed;
            px = e.X + e.Vx * travelTime;
            py = e.Y + e.Vy * travelTime;
            px = Clamp(px, 18, ArenaWidth - 18);
            py = Clamp(py, 18, ArenaHeight - 18);
        }

        return (px, py);
    }

    //  GUESS FACTOR (unchanged)
    private bool ShouldUseGf(EnemyData target)
    {
        if (target.ScanCount < 20) return false;
        var seg = GetGfSegment(target);
        var sum = 0;
        for (var b = 0; b < GfBins; b++) sum += gfBins[seg, b];
        return sum >= 15;
    }

    private int GetGfSegment(EnemyData e)
    {
        var velSeg = Math.Abs(e.Speed) < 4 ? 0 : 1;
        var distSeg = DistanceTo(e.X, e.Y) < 350 ? 0 : 1;
        return velSeg * 2 + distSeg;
    }

    private (double x, double y) GfPredict(EnemyData e, double bSpeed)
    {
        var seg = GetGfSegment(e);
        var bin = BestGfBin(seg);
        var gf = (bin - (GfBins - 1) / 2.0) / ((GfBins - 1) / 2.0);
        var mea = MaxEscapeAngle(bSpeed);
        var offsetAngle = gf * mea;
        var absBearing = AbsBearing(X, Y, e.X, e.Y);
        var aimAngle = absBearing + offsetAngle;
        var dist = DistanceTo(e.X, e.Y);
        var px = X + Math.Cos(ToRad(aimAngle)) * dist;
        var py = Y + Math.Sin(ToRad(aimAngle)) * dist;
        return (Clamp(px, 18, ArenaWidth - 18), Clamp(py, 18, ArenaHeight - 18));
    }

    private void CreateGfWave(EnemyData enemy, double power)
    {
        var lateralVelocity = enemy.Speed *
            Math.Sin(ToRad(enemy.Direction - AbsBearing(X, Y, enemy.X, enemy.Y)));
        gfWaves.Add(new GfWave
        {
            StartX = X, StartY = Y,
            StartBearing = AbsBearing(X, Y, enemy.X, enemy.Y),
            BulletSpeed = BulletSpeed(power),
            Direction = lateralVelocity >= 0 ? 1 : -1,
            FireTurn = TurnNumber,
            TargetId = enemy.Id,
            Segment = GetGfSegment(enemy)
        });
    }

    private void UpdateGfWaves()
    {
        for (var i = gfWaves.Count - 1; i >= 0; i--)
        {
            var wave = gfWaves[i];
            if (!enemies.TryGetValue(wave.TargetId, out var enemy))
            { gfWaves.RemoveAt(i); continue; }

            var radius = wave.BulletSpeed * (TurnNumber - wave.FireTurn);
            var dist = Dist(wave.StartX, wave.StartY, enemy.X, enemy.Y);

            if (dist <= radius + 22)
            {
                var offset = NormRel(AbsBearing(wave.StartX, wave.StartY, enemy.X, enemy.Y) - wave.StartBearing);
                var mea = MaxEscapeAngle(wave.BulletSpeed);
                var gf = Clamp(offset / mea, -1, 1) * wave.Direction;
                var index = (int)Math.Round((gf + 1) * (GfBins - 1) / 2.0);
                for (var b = Math.Max(0, index - 2); b <= Math.Min(GfBins - 1, index + 2); b++)
                    gfBins[wave.Segment, b] += 3 - Math.Abs(b - index);
                gfWaves.RemoveAt(i);
            }
            else if (TurnNumber - wave.FireTurn > 95) gfWaves.RemoveAt(i);
        }
    }

    private int BestGfBin(int segment)
    {
        var best = GfBins / 2;
        for (var i = 0; i < GfBins; i++)
            if (gfBins[segment, i] > gfBins[segment, best]) best = i;
        return best;
    }

    private static double MaxEscapeAngle(double bulletSpeed)
        => Math.Asin(Math.Min(1.0, 8.0 / bulletSpeed)) * 180.0 / Math.PI;

    //  WALL SMOOTHING
    private double WallSmooth(double angle)
    {
        for (var i = 0; i < 25; i++)
        {
            var tx = X + Math.Cos(ToRad(angle)) * 130;
            var ty = Y + Math.Sin(ToRad(angle)) * 130;
            if (tx >= WallMargin && tx <= ArenaWidth - WallMargin &&
                ty >= WallMargin && ty <= ArenaHeight - WallMargin)
                break;
            angle += moveDir >= 0 ? 5 : -5;
        }
        return angle;
    }

    //  CLEANUP
    private void Cleanup()
    {
        var stale = enemies.Where(kv =>
            TurnNumber - kv.Value.LastSeenTurn < 0 ||
            TurnNumber - kv.Value.LastSeenTurn > ForgetTurns)
            .Select(kv => kv.Key).ToList();
        foreach (var id in stale) enemies.Remove(id);
        waves.RemoveAll(w => TurnNumber - w.FireTurn > 100);
    }

    private void ResetRoundStateIfNeeded()
    {
        if (lastObservedTurn >= 0 && TurnNumber < lastObservedTurn)
        {
            enemies.Clear();
            waves.Clear();
            gfWaves.Clear();
            targetId = -1;
            weakestNearbyId = -1;
            isGangedUp = false;
            fullScanMode = true;
            fullScanStartTurn = TurnNumber;
            collisionEscapeTicks = 0;
            strafeTicks = 0;
            lastTargetSwitchTurn = -999;
        }

        lastObservedTurn = TurnNumber;
    }

    private bool IsFresh(EnemyData enemy, int maxAge)
    {
        var age = TurnNumber - enemy.LastSeenTurn;
        return age >= 0 && age <= maxAge;
    }

    //  UTILITIES
    private static double BulletSpeed(double power) => 20 - 3 * power;
    private static double Dist(double x1, double y1, double x2, double y2)
        => Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
    private static double AbsBearing(double x1, double y1, double x2, double y2)
        => NormAbs(Math.Atan2(y2 - y1, x2 - x1) * 180.0 / Math.PI);
    private static double NormAbs(double a) { a %= 360; if (a < 0) a += 360; return a; }
    private static double NormRel(double a) { a %= 360; if (a > 180) a -= 360; if (a < -180) a += 360; return a; }
    private static double ToRad(double deg) => deg * Math.PI / 180.0;
    private static double Clamp(double v, double lo, double hi) => Math.Max(lo, Math.Min(hi, v));

    //  DATA CLASSES
    private sealed class EnemyWave
    {
        public int SourceId;
        public double X, Y, Speed, Bearing;
        public int FireTurn;
    }

    private sealed class GfWave
    {
        public double StartX, StartY, StartBearing, BulletSpeed;
        public int Direction, FireTurn, TargetId, Segment;
    }

    private sealed class EnemyData
    {
        public int Id;
        public double X, Y, Direction, Speed, Energy;
        public double PrevDirection, PrevSpeed;
        public int LastSeenTurn, ScanCount;

        public double SmoothTurnRate;
        public double Vx, Vy;

        public double EstTurnRate => SmoothTurnRate;

        private static double NormRel(double a)
        { while (a >= 180) a -= 360; while (a < -180) a += 360; return a; }

        public static EnemyData FromScan(ScannedBotEvent e, EnemyData prev)
        {
            var rawTurnRate = NormRel(e.Direction - (prev?.Direction ?? e.Direction));
            var smoothTurnRate = prev != null
                ? prev.SmoothTurnRate * 0.3 + rawTurnRate * 0.7
                : rawTurnRate;

            var deltaTurn = prev != null ? Math.Max(1, e.TurnNumber - prev.LastSeenTurn) : 1;
            var measuredVx = prev != null ? (e.X - prev.X) / deltaTurn : 0.0;
            var measuredVy = prev != null ? (e.Y - prev.Y) / deltaTurn : 0.0;
            var dirRad = e.Direction * Math.PI / 180.0;
            var directionalVx = Math.Cos(dirRad) * e.Speed;
            var directionalVy = Math.Sin(dirRad) * e.Speed;
            var vx = measuredVx * 0.6 + directionalVx * 0.4;
            var vy = measuredVy * 0.6 + directionalVy * 0.4;

            return new EnemyData
            {
                Id = e.ScannedBotId,
                X = e.X, Y = e.Y,
                Direction = e.Direction,
                PrevDirection = prev?.Direction ?? e.Direction,
                Speed = e.Speed,
                PrevSpeed = prev?.Speed ?? e.Speed,
                Energy = e.Energy,
                LastSeenTurn = e.TurnNumber,
                ScanCount = (prev?.ScanCount ?? 0) + 1,
                SmoothTurnRate = smoothTurnRate,
                Vx = vx, Vy = vy
            };
        }
    }
}
