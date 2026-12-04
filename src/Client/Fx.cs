using System;
using System.Collections.Generic;
using System.Linq;
using Alta.Networking;
using Alta.Utilities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Runeworks;

// One playing effect. It owns everything under Root and is destroyed with it when Tick says it's done.
internal abstract class Effect
{
    public GameObject Root;
    public float Start, Length;
    public int Handle;
    public uint Remote;
    protected FxOptions Options;
    protected Vector3 At;
    protected System.Random Rng;
    private bool _follows;

    public bool Holds => Options.Duration < 0f;

    public void Begin(string name, Vector3 at, FxOptions o, float defaultLength)
    {
        Options = o;
        _follows = o.Follow != null || o.FollowAt != null;
        At = Where() ?? at;
        Rng = new System.Random(o.Seed != 0 ? o.Seed : UnityEngine.Random.Range(1, int.MaxValue));
        Length = o.Duration > 0f ? o.Duration : o.Duration < 0f ? 1e9f : defaultLength;
        Start = Time.time;
        Root = new GameObject("Runeworks " + name);
        Root.transform.position = At;
        Root.transform.rotation = Quaternion.Euler(0f, o.Yaw, 0f);
        Build();
    }

    protected abstract void Build();

    // Time since it started, 0 to Length.
    protected float Age => Time.time - Start;

    // 0 at the start, 1 once `inTime` has passed, back down to 0 over the last `outTime` seconds.
    protected float Envelope(float inTime, float outTime)
    {
        float a = Age;
        float rise = inTime <= 0f ? 1f : Mathf.Clamp01(a / inTime);
        float fall = outTime <= 0f ? 1f : Mathf.Clamp01((Length - a) / outTime);
        return Mathf.Min(rise, fall);
    }

    // Where the followed thing is now; null when it's gone (or nothing is followed).
    protected Vector3? Where()
    {
        if (Options.Follow != null) return Options.Follow.position;
        return Options.FollowAt?.Invoke();
    }

    // Moves with what it follows. False when that's gone.
    public bool Move()
    {
        if (!_follows) return true;
        if (Where() is not { } p) return false;
        At = p;
        Root.transform.position = p;
        return true;
    }

    // Fades out from now (Fx.Stop).
    public virtual void Release(float fade = 0.6f)
    {
        if (Length > Age + fade) Length = Age + fade;
    }

    // False when it's finished.
    public virtual bool Tick() => Age < Length;

    // Meshes and materials made for this effect, destroyed with it so nothing builds up.
    private readonly List<Object> _owned = new();

    protected T Own<T>(T thing) where T : Object
    {
        _owned.Add(thing);
        return thing;
    }

    public virtual void End()
    {
        foreach (var o in _owned) if (o != null) Object.Destroy(o);
        _owned.Clear();
        if (Root != null) Object.Destroy(Root);
        Root = null;
    }

    protected GameObject Child(string name, Mesh mesh, Material material, Vector3 local = default)
    {
        var go = new GameObject(name);
        go.transform.SetParent(Root.transform, false);
        go.transform.localPosition = local;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    // A light for the effect; none for held effects that stay put (placed markers: there can be many).
    protected Light AddLight(Color colour, float range, float intensity, bool perPixel)
    {
        if (Holds && !_follows) return null;
        var l = Root.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = colour;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        l.renderMode = perPixel ? LightRenderMode.ForcePixel : LightRenderMode.ForceVertex;
        return l;
    }

    protected float Rand(float min, float max) => min + (float)Rng.NextDouble() * (max - min);

    // One of the game's own sounds, here (unless the options say Silent).
    protected void Sound(SoundEffect effect, Vector3? at = null)
    {
        if (!Options.Silent && Root != null) Sounds.At(effect, at ?? At, Root);
    }

    // Child effects (a beam's shockwave) take the parent's rainbow and silence.
    protected FxOptions Sub(FxOptions o)
    {
        o.Rainbow |= Options.Rainbow;
        o.Silent = true;
        return o;
    }

    // One particle system: a burst of `count` from a small sphere (or `rate` a second, looping, for effects that
    // hold), fading from `start` to `end` colour. Stretch draws them as streaks along their motion; spin turns them.
    protected ParticleSystem Particles(Color start, Color end, int count, float lifeMin, float lifeMax, float speedMin, float speedMax,
        float size, float sizeJitter, float gravity, float shapeRadius, bool glow, Texture2D texture = null,
        bool stretch = false, bool spin = false, float rate = 0f, float height = -1f, bool local = false)
    {
        var go = new GameObject("particles");
        go.transform.SetParent(Root.transform, false);
        go.transform.localPosition = new Vector3(0f, height >= 0f ? height : 0.3f * Mathf.Min(1f, Options.Scale), 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = rate > 0f ? 1f : 0.3f;
        main.loop = rate > 0f;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifeMin, lifeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speedMin, speedMax);
        main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Max(0.01f, size - sizeJitter), size + sizeJitter);
        main.startColor = start;
        main.gravityModifier = gravity;
        main.simulationSpace = local ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
        main.maxParticles = rate > 0f ? Mathf.CeilToInt(rate * lifeMax) + 10 : count + 10;
        if (spin) main.startRotation = new ParticleSystem.MinMaxCurve(0f, 2f * Mathf.PI);
        var emission = ps.emission;
        emission.rateOverTime = rate;
        if (count > 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = shapeRadius;
        var colour = ps.colorOverLifetime;
        colour.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
            new[] { new GradientAlphaKey(start.a, 0f), new GradientAlphaKey(start.a * 0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
        colour.color = g;
        var sizeOver = ps.sizeOverLifetime;
        sizeOver.enabled = true;
        sizeOver.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.6f, 1f, 1.4f));
        if (spin)
        {
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
        }
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Own(Materials.Instance(texture ?? Textures.Soft, glow));
        renderer.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        if (stretch)
        {
            renderer.velocityScale = 0.12f;
            renderer.lengthScale = 1.5f;
        }
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        ps.Play();
        return ps;
    }

    // Stops looping particles under it, so they die out on their own.
    protected void StopEmitting()
    {
        if (Root == null) return;
        foreach (var ps in Root.GetComponentsInChildren<ParticleSystem>()) ps.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }
}

// What client mods call to draw an effect here, and what the server's messages land on. Main thread only.
public static class Fx
{
    // Effects that come and go, at most (held ones don't count); and how many start in one frame, so a burst of them
    // (a group teleport, lit places, walking into a town of markers) spreads over a few frames instead of one.
    private const int MaxLive = 40, StartsPerFrame = 2;
    // Effects that hold (placed markers) are drawn only within Near metres, and put away beyond Far.
    private const float Near = 90f, Far = 140f;

    private static readonly Dictionary<string, Func<Effect>> Templates = new(StringComparer.OrdinalIgnoreCase)
    {
        ["rune-circle"] = () => new RuneCircle(),
        ["rune-float"] = () => new RuneFloat(),
        ["rune-ring"] = () => new RuneRing(),
        ["rune-halo"] = () => new RuneHalo(),
        ["sky-beam"] = () => new SkyBeam(),
        ["ray"] = () => new Ray(),
        ["shockwave"] = () => new Shockwave(),
        ["lightning"] = () => new LightningEffect(false),
        ["sparks"] = () => new LightningEffect(true),
        ["arc"] = () => new ArcEffect(),
        ["fire-burst"] = () => new Burst(Burst.Kind.Fire),
        ["frost-burst"] = () => new Burst(Burst.Kind.Frost),
        ["arcane-burst"] = () => new Burst(Burst.Kind.Arcane),
        ["holy-light"] = () => new Burst(Burst.Kind.Holy),
        ["smoke-puff"] = () => new Burst(Burst.Kind.Smoke),
        ["water-splash"] = () => new Burst(Burst.Kind.Water),
        ["poison-cloud"] = () => new Burst(Burst.Kind.Poison),
        ["nature-bloom"] = () => new Burst(Burst.Kind.Nature),
        ["earth-shards"] = () => new Burst(Burst.Kind.Earth),
        ["wind-gust"] = () => new Burst(Burst.Kind.Wind),
        ["marker"] = () => new Marker(),
        ["aura"] = () => new Aura(),
        ["seen"] = () => new Seen(),
        ["trail"] = () => new Trail(),
        ["beacon"] = () => new Beacon(),
        ["tether"] = () => new Tether(),
        ["sky-dim"] = () => new SkyDim(),
        ["bifrost-scorch"] = () => new GroundScorch(),
        ["earth-crack"] = () => new GroundScorch(Scorches.CracksName),
        ["bifrost"] = () => new Bifrost(),
        ["bifrost-bridge"] = () => new Bridge(),
    };

    private sealed class Pending
    {
        public int Handle;
        public uint Remote;
        public string Name;
        public Vector3 At;
        public FxOptions Options;
        public float When;     // Delay: start at this time
        public Effect Live;    // a held effect: drawn while near
        public bool Queued;    // waiting in Ready to start
    }

    private static readonly List<Effect> Live = new();
    private static readonly List<Pending> Waiting = new();
    private static readonly List<Pending> Held = new();
    private static readonly Queue<Pending> Ready = new();
    private static readonly HashSet<string> Unknown = new();
    // Debug (Screenshots on): pictures of each effect as it plays, in UserData/Runeworks/shots.
    private static readonly List<(float at, string name)> Shots = new();

    private static int _nextHandle;
    private static float _nextPark;

    public static IEnumerable<string> Names => Templates.Keys;

    // Draws an effect here (no one else sees it; the server's Fx.Play sends one to everyone near). The handle stops
    // it (Fx.Stop); 0 when there's no such effect.
    public static int Show(string effect, Vector3 position, FxOptions options = null) =>
        Queue(effect, position, options ?? FxOptions.Default, 0);

    // Ends an effect, fading it out.
    public static void Stop(int handle)
    {
        if (handle == 0) return;
        StopWhere(p => p.Handle == handle, e => e.Handle == handle);
    }

    internal static void Received(FxMessage m)
    {
        if ((m.Flags & (uint)FxFlags.Stop) != 0)
        {
            if (m.Id != 0) StopWhere(p => p.Remote == m.Id, e => e.Remote == m.Id);
            return;
        }
        var flags = (FxFlags)m.Flags;
        var o = new FxOptions
        {
            Color = FxWire.Unpack(m.Color), Scale = m.Scale <= 0f ? 1f : m.Scale, Duration = m.Duration, Delay = m.Delay,
            Yaw = m.Yaw, Pattern = m.Pattern ?? "", Seed = (int)m.Seed, Rainbow = (flags & FxFlags.Rainbow) != 0,
            Silent = (flags & FxFlags.Silent) != 0, Target = (flags & FxFlags.HasTarget) != 0 ? m.Target : null,
            FollowAt = m.Follow != 0 ? FollowEntity(m.Follow) : null, FollowId = m.Follow,
        };
        // A placed effect sent again (after a respawn) is already here: keep it rather than build it again.
        if (m.Id != 0 && o.Duration < 0f && Held.Exists(h => h.Remote == m.Id)) return;
        Queue(m.Name, m.Position, o, m.Id);
    }

    // Where an entity is now: a player's feet, else the entity itself.
    internal static Func<Vector3?> FollowEntity(uint id)
    {
        PlayerController body = null;
        Transform found = null;
        return () =>
        {
            if (body != null) return body.PlayerFeetPosition;
            if (found != null) return found.position;
            var entity = NetworkSceneManager.Current?.GetEntity(id);
            if (entity == null) return null;
            body = entity.GetComponentInChildren<PlayerController>();
            found = entity.transform;
            return body != null ? body.PlayerFeetPosition : found.position;
        };
    }

    private static int Queue(string effect, Vector3 position, FxOptions options, uint remote)
    {
        if (!Templates.ContainsKey(effect ?? ""))
        {
            if (Unknown.Add(effect ?? ""))
                Core.Log.Warning($"No effect called \"{effect}\" (this Runeworks has {string.Join(", ", Templates.Keys)}).");
            return 0;
        }
        var p = new Pending { Handle = ++_nextHandle, Remote = remote, Name = effect, At = position, Options = options };
        if (options.Delay > 0f)
        {
            p.When = Time.time + options.Delay;
            Waiting.Add(p);
        }
        else if (options.Duration < 0f && options.Follow == null && options.FollowAt == null) Held.Add(p); // drawn when near
        else Start(p);
        return p.Handle;
    }

    // Starts it within the next frames (StartsPerFrame at a time).
    private static void Start(Pending p)
    {
        p.Queued = true;
        Ready.Enqueue(p);
    }

    private static Effect Begin(Pending p)
    {
        int passing = 0;
        foreach (var live in Live) if (!live.Holds) passing++;
        for (int i = 0; passing >= MaxLive && i < Live.Count; i++)
        {
            if (Live[i].Holds) continue;
            Live[i].End();
            Live.RemoveAt(i--);
            passing--;
        }
        var e = Templates[p.Name]();
        e.Handle = p.Handle;
        e.Remote = p.Remote;
        try
        {
            e.Begin(p.Name, p.At, p.Options, 2f);
            Live.Add(e);
            if (RuneworksClient.Screenshots && !e.Holds)
                foreach (var t in new[] { 0.1f, 0.3f, 0.9f, 1.6f, 2.6f })
                    Shots.Add((Time.time + t, $"{p.Name}{(string.IsNullOrEmpty(p.Options.Pattern) ? "" : "-" + p.Options.Pattern)}-{t:F1}s"));
            return e;
        }
        catch (Exception ex)
        {
            Core.Log.Error($"Effect {p.Name} failed: {ex}");
            e.End();
            return null;
        }
    }

    private static void StopWhere(Predicate<Pending> pending, Predicate<Effect> live, bool fade = true)
    {
        Waiting.RemoveAll(pending);
        foreach (var p in Ready) if (pending(p)) p.Queued = false; // dropped when it comes up
        foreach (var h in Held.Where(h => pending(h) && h.Live != null)) h.Live.Release(0f);
        Held.RemoveAll(pending);
        foreach (var e in Live.Where(e => live(e)))
        {
            if (fade) e.Release();
            else e.Release(0f);
        }
    }

    internal static void Tick()
    {
        for (int i = Waiting.Count - 1; i >= 0; i--)
        {
            var p = Waiting[i];
            if (Time.time < p.When) continue;
            Waiting.RemoveAt(i);
            p.Options = p.Options.Copy();
            p.Options.Delay = 0f;
            if (p.Options.Duration < 0f && p.Options.Follow == null && p.Options.FollowAt == null) Held.Add(p);
            else Start(p);
        }
        Park();
        // Effects started this frame (including ones effects spawn while ticking, which wait for the next).
        for (int started = 0; started < StartsPerFrame && Ready.Count > 0;)
        {
            var p = Ready.Dequeue();
            if (!p.Queued) continue;
            p.Queued = false;
            p.Live = Begin(p);
            started++;
        }
        for (int i = Live.Count - 1; i >= 0; i--)
        {
            var e = Live[i];
            bool going;
            try
            {
                going = e.Root != null && e.Move() && e.Tick();
            }
            catch (Exception ex)
            {
                Core.Log.Error($"Effect failed: {ex.Message}");
                going = false;
            }
            if (going) continue;
            e.End();
            Live.RemoveAt(i);
            foreach (var h in Held) if (h.Live == e) h.Live = null;
        }
        Lightning.Tick();
        for (int i = Shots.Count - 1; i >= 0; i--)
        {
            if (Time.time < Shots[i].at) continue;
            var dir = System.IO.Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "Runeworks", "shots");
            System.IO.Directory.CreateDirectory(dir);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"{DateTime.Now:HHmmss}-{Shots[i].name}.png"));
            Shots.RemoveAt(i);
        }
    }

    // Held effects come out when the player is near them and go away when they're far (twice a second).
    private static void Park()
    {
        if (Held.Count == 0 || Time.time < _nextPark) return;
        _nextPark = Time.time + 0.5f;
        var body = PlayerController.Current;
        if (body == null) return;
        var me = body.PlayerFeetPosition;
        foreach (var h in Held)
        {
            float d = Vector3.Distance(me, h.At);
            if (h.Live == null && !h.Queued && d < Near) Start(h);
            else if (h.Live != null && d > Far)
            {
                h.Live.End();
                Live.Remove(h.Live);
                h.Live = null;
            }
        }
    }

    // Every effect gone at once (leaving the world).
    internal static void Clear()
    {
        foreach (var e in Live) e.End();
        Live.Clear();
        Waiting.Clear();
        Held.Clear();
        Ready.Clear();
    }

    public static int Count => Live.Count + Waiting.Count + Held.Count + Ready.Count;
}
