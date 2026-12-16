using System;

/// <summary>
/// One Euro filter (Casiez et al. 2012): low jitter at low speed, low lag at high speed.
/// Pure C#, allocation free. Used to reduce camera hand-tracking tremor.
/// </summary>
public sealed class OneEuroFilter
{
    public float MinCutoff = 1.0f;   // Hz, lower = smoother when still
    public float Beta = 0.3f;        // higher = less lag when moving fast
    public float DCutoff = 1.0f;     // Hz, cutoff of the derivative filter

    float _x, _dx;
    bool _init;

    public void Reset() { _init = false; }

    public float Filter(float value, float dt)
    {
        if (dt <= 1e-5f) return _init ? _x : value;
        if (!_init)
        {
            _init = true; _x = value; _dx = 0f;
            return value;
        }
        float dRaw = (value - _x) / dt;
        _dx += Alpha(DCutoff, dt) * (dRaw - _dx);
        float cutoff = MinCutoff + Beta * Math.Abs(_dx);
        _x += Alpha(cutoff, dt) * (value - _x);
        return _x;
    }

    static float Alpha(float cutoff, float dt)
    {
        float tau = 1f / (2f * (float)Math.PI * cutoff);
        return 1f / (1f + tau / dt);
    }
}
