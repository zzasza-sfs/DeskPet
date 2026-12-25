namespace DeskPet;

internal enum PetMoodMotion
{
    Normal,
    Laugh,
    Hungry,
    Sad,
    Sleepy,
    Dizzy,
    Working,
    Dancing
}

internal sealed class PetAnimator
{
    private const double Stiffness = 175.0;
    private const double Damping = 17.5;
    private const double FixedStep = 1.0 / 120.0;

    private readonly Random _rng = new();

    private double _time;
    private double _accumulator;

    private double _pulseSx, _pulseSy, _pulseTx, _pulseTy, _rot;
    private double _vPulseSx, _vPulseSy, _vPulseTx, _vPulseTy, _vRot;

    private double _sadness;
    private double _excitement;
    private double _dragTilt;
    private double _petTilt;
    private double _petIntensity;
    private double _dizzyTimer;
    private double _musicBeat;
    private double _nextIdleAt = 4.5;

    private double _hoverScale = 1.0;
    private double _vHoverScale;
    private double _targetHoverScale = 1.0;

    private bool _walking;
    private double _walkPhase;
    private PetMoodMotion _moodMotion = PetMoodMotion.Normal;

    public double ScaleX { get; private set; } = 1.0;
    public double ScaleY { get; private set; } = 1.0;
    public double Rotate { get; private set; }
    public double OffsetX { get; private set; }
    public double OffsetY { get; private set; }

    private double _wearAngle, _vWearAngle;
    private double _wearOx, _vWearOx;
    private double _wearOy, _vWearOy;
    public double WearAngle { get; private set; }
    public double WearOffsetX { get; private set; }
    public double WearOffsetY { get; private set; }

    public PetMoodMotion MoodMotion => _moodMotion;

    public void SetSadness(double value) => _sadness = Math.Clamp(value, 0.0, 1.0);
    public void SetMoodMotion(PetMoodMotion motion) => _moodMotion = motion;
    public void SetMusicBeat(double level) => _musicBeat = Math.Clamp(level, 0.0, 1.0);
    public void SetDragTilt(double degrees) => _dragTilt = Math.Clamp(degrees, -9.5, 9.5);
    public void SetHover(bool active) => _targetHoverScale = active ? 1.045 : 1.0;

    public void SetWalking(bool walking)
    {
        if (_walking == walking) return;
        _walking = walking;
        if (!walking) _walkPhase = 0;
    }

    public void PulseClick()
    {
        _pulseSy = -0.075;
        _pulseSx = 0.048;
        _vPulseSy = 0;
        _vPulseSx = 0;
        _excitement = Math.Min(1.0, _excitement + 0.30);
    }

    public void PulseFeed()
    {
        _pulseSy = 0.065;
        _pulseSx = -0.040;
        _vPulseTy = -135;
        _excitement = Math.Min(1.0, _excitement + 0.65);
    }

    public void PulseEmoteSwitch()
    {
        _pulseSy = Math.Clamp(_pulseSy + 0.024, -0.11, 0.10);
        _pulseSx = Math.Clamp(_pulseSx - 0.016, -0.09, 0.10);
    }

    public void PulsePet(double direction)
    {
        var dir = direction >= 0 ? 1.0 : -1.0;
        _pulseSy = Math.Clamp(_pulseSy - 0.026, -0.08, 0.08);
        _pulseSx = Math.Clamp(_pulseSx + 0.030, -0.07, 0.09);
        _petTilt = Math.Clamp(dir * 3.5, -4.5, 4.5);
        _petIntensity = Math.Min(1.0, _petIntensity + 0.55);
        _excitement = Math.Min(1.0, _excitement + 0.18);
    }

    public void PulseDizzy()
    {
        _dizzyTimer = 1.4;
        _vRot = (_rng.Next(2) == 0 ? 1 : -1) * 72.0;
        _pulseSx = 0.052;
        _pulseSy = -0.046;
        _vPulseTx = (_rng.Next(2) == 0 ? 1 : -1) * 32.0;
        _excitement = 0.75;
    }

    public void PulseLand(double impactStrength = 1.0)
    {
        var s = Math.Clamp(impactStrength, 0.5, 1.35);
        _pulseSy = -0.052 * s;
        _pulseSx = 0.036 * s;
        _vPulseTy = 18.0 * s;
    }

    public void Update(double dt)
    {
        if (dt <= 0) return;
        if (dt > 0.1) dt = 0.1;

        _accumulator += dt;

        var steps = 0;
        while (_accumulator >= FixedStep && steps < 10)
        {
            Step(FixedStep);
            _accumulator -= FixedStep;
            steps++;
        }

        if (steps >= 10) _accumulator = 0;

        Compose();
    }

    private void Step(double dt)
    {
        _time += dt;

        var k = Stiffness;
        var c = Damping;

        _vPulseSx += (-k * _pulseSx - c * _vPulseSx) * dt;
        _pulseSx += _vPulseSx * dt;

        _vPulseSy += (-k * _pulseSy - c * _vPulseSy) * dt;
        _pulseSy += _vPulseSy * dt;

        _vPulseTx += (-k * 1.15 * _pulseTx - c * 1.15 * _vPulseTx) * dt;
        _pulseTx += _vPulseTx * dt;

        _vPulseTy += (-k * _pulseTy - c * _vPulseTy) * dt;
        _pulseTy += _vPulseTy * dt;

        var targetTilt = Math.Abs(_dragTilt) > 0.05 ? _dragTilt : _petTilt;
        var rotK = k * 0.45;
        var rotC = c * 0.80;
        _vRot += (-rotK * (_rot - targetTilt) - rotC * _vRot) * dt;
        _rot += _vRot * dt;
        _rot = Math.Clamp(_rot, -14.0, 14.0);

        _vHoverScale += (-k * 0.75 * (_hoverScale - _targetHoverScale) - c * _vHoverScale) * dt;
        _hoverScale += _vHoverScale * dt;

        if (_walking) _walkPhase += dt * 5.8;

        if (_time > _nextIdleAt)
        {
            _nextIdleAt = _time + 7.5 + _rng.NextDouble() * 9.0;
            if (_moodMotion is not PetMoodMotion.Sleepy and not PetMoodMotion.Working and not PetMoodMotion.Dancing)
            {
                _pulseSx += (_rng.NextDouble() - 0.5) * 0.016;
                _vRot += (_rng.NextDouble() - 0.5) * 4.2;
            }
        }

        if (_dizzyTimer > 0)
            _dizzyTimer = Math.Max(0, _dizzyTimer - dt);

        _petTilt *= Math.Exp(-dt * 4.2);
        _petIntensity *= Math.Exp(-dt * 2.6);
        _excitement *= Math.Exp(-dt * 1.8);

        var walkHeadSway = _walking ? Math.Sin(_walkPhase * 0.5) * 4.2 : 0.0;
        var walkHeadLagX = _walking ? Math.Sin(_walkPhase * 0.5 - 0.55) * 1.8 : 0.0;
        var walkHeadBobY = _walking ? -Math.Abs(Math.Sin(_walkPhase)) * 1.5 : 0.0;

        var targetWearAng = walkHeadSway + _rot * 0.50 + _petTilt * 0.55;
        var targetWearOx = walkHeadLagX - _rot * 0.14;
        var targetWearOy = walkHeadBobY - _pulseSy * 10.0;

        const double wk = 145.0, wc = 14.0;
        _vWearAngle += (-wk * (_wearAngle - targetWearAng) - wc * _vWearAngle) * dt;
        _wearAngle += _vWearAngle * dt;
        _wearAngle = Math.Clamp(_wearAngle, -12.0, 12.0);

        _vWearOx += (-wk * (_wearOx - targetWearOx) - wc * _vWearOx) * dt;
        _wearOx += _vWearOx * dt;

        _vWearOy += (-wk * (_wearOy - targetWearOy) - wc * _vWearOy) * dt;
        _wearOy += _vWearOy * dt;
    }

    private void Compose()
    {
        var isSleepy = _moodMotion == PetMoodMotion.Sleepy;
        var isLaugh = _moodMotion == PetMoodMotion.Laugh;
        var isHungry = _moodMotion == PetMoodMotion.Hungry;
        var isWorking = _moodMotion == PetMoodMotion.Working;
        var isDancing = _moodMotion == PetMoodMotion.Dancing;
        var isDizzy = _dizzyTimer > 0 || _moodMotion == PetMoodMotion.Dizzy;

        var rate = isSleepy ? 0.95 : (isWorking ? 1.55 : (1.85 + _excitement * 1.1));
        var amp = isSleepy ? 0.014 : (0.009 + _excitement * 0.0045);
        var breath = Math.Sin(_time * rate) * amp;

        var sad = _sadness;
        var damp = 1.0 - sad * 0.55;

        var baseY = 1.0 - sad * 0.045;
        var baseX = 1.0 + sad * 0.020;

        double moodSy = 0, moodSx = 0, moodRot = 0, moodOx = 0, moodOy = 0;

        if (isLaugh)
        {
            var laughWave = Math.Sin(_time * 12.5);
            moodSy = laughWave * 0.014;
            moodSx = -laughWave * 0.012;
            moodOy = -Math.Abs(Math.Sin(_time * 6.25)) * 1.7;
            moodRot = Math.Sin(_time * 6.25) * 1.2;
        }
        else if (isHungry)
        {
            var cycle = _time % 4.6;
            if (cycle < 0.70)
            {
                var env = Math.Sin(cycle / 0.70 * Math.PI);
                moodOx = Math.Sin(_time * 22.0) * 0.75 * env;
                moodSy = -0.008 * env;
            }
            moodRot = Math.Sin(_time * 1.2) * 0.9;
        }
        else if (isDancing && !_walking)
        {
            var groove = 0.45 + _musicBeat * 0.75;
            moodRot = Math.Sin(_time * 6.0) * 4.2 * groove;
            moodSy = -Math.Abs(Math.Sin(_time * 6.0)) * 0.024 * groove;
            moodSx = Math.Abs(Math.Sin(_time * 6.0)) * 0.018 * groove;
            moodOy = -Math.Abs(Math.Sin(_time * 6.0)) * 2.8 * groove;
        }
        else if (isWorking && !_walking)
        {
            // 坐在电脑桌前敲键盘工作：保持与椅背/桌面对齐的端正坐姿（不再整体下沉压扁），仅保留轻快敲键微动与偶尔专注点头
            var burst = Math.Sin(_time * 1.9) > -0.35 ? 1.0 : 0.25;
            var tap = Math.Abs(Math.Sin(_time * 13.5)) * burst;
            var nodCycle = _time % 3.8;
            var thinkNod = nodCycle < 0.65 ? Math.Sin(nodCycle / 0.65 * Math.PI) * 1.4 : 0.0;

            moodSy = -tap * 0.008;
            moodSx = tap * 0.006;
            moodRot = 0.4 + Math.Sin(_time * 13.5) * 0.55 * burst + thinkNod;
            moodOx = Math.Sin(_time * 6.75) * 0.40 * burst;
            moodOy = tap * 0.8;
        }
        else if (isSleepy && !_walking)
        {
            var nodWave = Math.Sin(_time * 0.95);
            moodRot = nodWave > 0 ? nodWave * 3.0 : nodWave * 0.8;
            moodSy = -Math.Max(0, nodWave) * 0.012;
        }

        if (isDizzy)
        {
            var fade = Math.Clamp(_dizzyTimer / 1.4, 0.25, 1.0);
            moodRot += Math.Sin(_time * 16.5) * 4.5 * fade;
            moodOx += Math.Sin(_time * 16.5 + 1.2) * 1.3 * fade;
            moodSx += Math.Sin(_time * 14.0) * 0.014 * fade;
        }

        if (_petIntensity > 0.02)
        {
            moodSy -= 0.014 * _petIntensity;
            moodSx += 0.018 * _petIntensity;
            moodRot += Math.Sin(_time * 7.5) * 1.2 * _petIntensity;
        }

        var walkBounce = _walking ? Math.Abs(Math.Sin(_walkPhase)) * 0.012 : 0.0;
        var walkLift = _walking ? -Math.Abs(Math.Sin(_walkPhase)) * 1.5 : 0.0;
        var walkSway = _walking ? Math.Sin(_walkPhase * 0.5) * 1.2 : 0.0;

        ScaleY = (baseY + breath * damp + moodSy - walkBounce) * (1.0 + _pulseSy) * _hoverScale;
        ScaleX = (baseX - breath * 0.72 * damp + moodSx + walkBounce * 0.40) * (1.0 + _pulseSx) * _hoverScale;
        Rotate = Math.Clamp(_rot + walkSway + moodRot, -16.0, 16.0);
        OffsetX = Math.Clamp(_pulseTx + moodOx, -7.0, 7.0);
        OffsetY = Math.Clamp(_pulseTy + moodOy + walkLift, -18.0, 10.0);

        var danceWearSway = isDancing && !_walking ? Math.Sin(_time * 6.0 - 0.35) * 2.8 * (0.45 + _musicBeat * 0.75) : 0.0;
        var workWearNod = isWorking && !_walking ? moodRot * 0.35 : 0.0;
        WearAngle = Math.Clamp(_wearAngle + danceWearSway + workWearNod, -12.0, 12.0);
        WearOffsetX = Math.Clamp(_wearOx, -4.5, 4.5);
        WearOffsetY = Math.Clamp(_wearOy, -5.0, 4.0);
    }
}
