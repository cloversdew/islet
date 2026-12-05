using System;

namespace DynamicIsland;

public sealed class Spring
{
    private const double SubStep = 1.0 / 240;

    public double Value;
    public double Target;
    public double Velocity;
    public double Stiffness;
    public double Damping;

    public Spring(double initial, double stiffness = 280, double damping = 24)
    {
        Value = Target = initial;
        Stiffness = stiffness;
        Damping = damping;
    }

    public bool AtRest => Math.Abs(Target - Value) < 0.05 && Math.Abs(Velocity) < 0.5;

    public void Step(double dt)
    {
        while (dt > 0)
        {
            double s = Math.Min(SubStep, dt);
            double accel = Stiffness * (Target - Value) - Damping * Velocity;
            Velocity += accel * s;
            Value += Velocity * s;
            dt -= s;
        }
    }

    public void Snap()
    {
        Value = Target;
        Velocity = 0;
    }
}
