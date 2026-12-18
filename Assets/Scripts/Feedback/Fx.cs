using UnityEngine;

// Partikel-Effekte aus Code (Dampf, Funken, Spritzer, Konfetti). Materialien liegen in Resources/Fx.
public static class Fx
{
    static Material alphaMat, addMat;

    static Material Mat(bool additive)
    {
        if (additive)
        {
            if (addMat == null) addMat = Resources.Load<Material>("Fx/ParticleAdd");
            return addMat;
        }
        if (alphaMat == null) alphaMat = Resources.Load<Material>("Fx/ParticleAlpha");
        return alphaMat;
    }

    static ParticleSystem Create(string name, Vector3 position, bool additive)
    {
        var go = new GameObject(name);
        go.transform.position = position;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = Mat(additive);

        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.playOnAwake = false;
        main.maxParticles = 300;
        var emission = ps.emission;
        emission.rateOverTime = 0f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.05f;
        return ps;
    }

    static Gradient Fade(Color color, float startAlpha = 1f)
    {
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(startAlpha, 0.6f), new GradientAlphaKey(0f, 1f) });
        return g;
    }

    // Einmaliger Ausstoß
    public static void Burst(Vector3 position, Color color, int count, float speed, float size, float life,
        float gravity = 0f, bool additive = false, float radius = 0.05f)
    {
        var ps = Create("Fx_Burst", position, additive);
        var main = ps.main;
        main.duration = 0.2f;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.6f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var shape = ps.shape;
        shape.radius = radius;
        var emission = ps.emission;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade(Color.white);
        ps.Play();
    }

    // Dauerhafter Ausstoß nach oben (Dampf, Funkeln). Rate mit SetRate steuern.
    public static ParticleSystem Emitter(Vector3 position, Color color, float speed, float size, float life,
        bool additive, float gravity = -0.05f, float growTo = 2f)
    {
        var ps = Create("Fx_Emitter", position, additive);
        ps.transform.rotation = Quaternion.LookRotation(Vector3.up);
        var main = ps.main;
        main.duration = 1f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
        main.startColor = color;
        main.gravityModifier = gravity;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.25f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        col.color = Fade(Color.white);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, growTo));
        ps.Play();
        return ps;
    }

    public static void SetRate(ParticleSystem ps, float rate)
    {
        if (ps == null) return;
        var emission = ps.emission;
        emission.rateOverTime = rate;
    }

    public static void SetColor(ParticleSystem ps, Color color)
    {
        if (ps == null) return;
        var main = ps.main;
        main.startColor = color;
    }

    public static void Confetti(Vector3 position)
    {
        Color[] colors =
        {
            new Color(0.85f, 0.64f, 0.25f), new Color(0.8f, 0.3f, 0.75f),
            new Color(0.45f, 0.75f, 0.25f), new Color(0.3f, 0.6f, 1f)
        };
        foreach (var c in colors) Burst(position, c, 10, 3.5f, 0.07f, 1.4f, 0.8f, true, 0.3f);
    }
}
