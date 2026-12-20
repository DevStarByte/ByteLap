using System;
using Godot;

// Meshes built in code: the track with kerbs, run-off and barriers, a start grid and grandstand, trees around it, and the cars.
public static class Models
{
    public static StandardMaterial3D Mat(Color c, bool unshaded = false, bool vertexColor = false)
    {
        var m = new StandardMaterial3D { AlbedoColor = c, Roughness = 0.6f };
        if (c.A < 1) m.Transparency = BaseMaterial3D.TransparencyEnum.Alpha;
        if (unshaded) m.ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded;
        if (vertexColor) { m.VertexColorUseAsAlbedo = true; m.VertexColorIsSrgb = true; }
        return m;
    }

    public static Node3D Track(Track t, Random rng)
    {
        var root = new Node3D();
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.SetNormal(Vector3.Up);
        Color asphalt = new(0.22f, 0.23f, 0.26f), white = new(0.95f, 0.95f, 0.95f), red = new(0.85f, 0.12f, 0.1f);
        float h = t.HalfW;
        Strip(st, t, -h, h, 0.02f, _ => asphalt);
        Strip(st, t, h - 0.7f, h - 0.4f, 0.03f, _ => white);
        Strip(st, t, -h + 0.4f, -h + 0.7f, 0.03f, _ => white);
        Strip(st, t, h, h + 1.5f, 0.05f, i => i / 2 % 2 == 0 ? red : white);
        Strip(st, t, -h - 1.5f, -h, 0.05f, i => i / 2 % 2 == 0 ? red : white);
        Color gravel = new(0.72f, 0.64f, 0.48f);
        Strip(st, t, h + 1.5f, h + Runoff, 0.01f, _ => gravel); // below the asphalt, so it never covers a nearby stretch
        Strip(st, t, -h - Runoff, -h - 1.5f, 0.01f, _ => gravel);

        // Checkered start line, two rows of 1 m squares.
        Vector2 p0 = t.P[0], tg = t.Tangent(0), n = t.Normal(0);
        for (int c = 0; c < (int)(h * 2); c++)
            for (int r = 0; r < 2; r++)
            {
                Vector2 o = p0 + n * (c - h) + tg * (r - 1f);
                Quad(st, V(o, 0.04f), V(o + n, 0.04f), V(o + n + tg, 0.04f), V(o + tg, 0.04f), (c + r) % 2 == 0 ? white : Colors.Black);
            }
        var trackMat = Mat(Colors.White, vertexColor: true);
        trackMat.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
        root.AddChild(new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = trackMat });

        // Start gantry: two posts and a beam.
        var gantryMat = Mat(new Color(0.15f, 0.16f, 0.2f));
        foreach (var side in new[] { -1, 1 })
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(0.6f, 7, 0.6f) }, Position = V(p0 + n * side * (h + 2.5f), 3.5f), MaterialOverride = gantryMat });
        root.AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new(1.2f, 1.4f, h * 2 + 5.6f) }, Position = V(p0, 7), MaterialOverride = Mat(new Color(1, 0.32f, 0.12f)),
            Rotation = new Vector3(0, -t.Angle(0), 0),
        });

        root.AddChild(Barriers(t));
        root.AddChild(Grandstand(t, rng));
        root.AddChild(Trees(t, rng));
        return root;
    }

    const float Runoff = 5;

    // Low wall at the outer edge of the run-off, in blue and white blocks; left out where another
    // stretch of track or the inside of a tight bend is closer than the wall.
    static Node3D Barriers(Track t)
    {
        float o = t.HalfW + Runoff + 0.5f;
        var xf = new System.Collections.Generic.List<(Transform3D, Color)>();
        foreach (var side in new[] { -1, 1 })
            for (int i = 0; i < t.N; i++)
            {
                int j = (i + 1) % t.N;
                Vector2 a = t.P[i] + t.Normal(i) * o * side, b = t.P[j] + t.Normal(j) * o * side, mid = (a + b) / 2;
                if (t.DistTo(mid) < o - 0.5f) continue;
                var basis = new Basis(Vector3.Up, -(b - a).Angle()) * Basis.FromScale(new Vector3(a.DistanceTo(b) + 0.05f, 1, 1));
                xf.Add((new Transform3D(basis, V(mid, 0.4f)), i / 3 % 2 == 0 ? new Color(0.15f, 0.35f, 0.8f) : new Color(0.92f, 0.92f, 0.95f)));
            }
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new BoxMesh { Size = new(1, 0.8f, 0.5f) }, InstanceCount = xf.Count };
        for (int i = 0; i < xf.Count; i++) { mm.SetInstanceTransform(i, xf[i].Item1); mm.SetInstanceColor(i, xf[i].Item2); }
        return new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = Mat(Colors.White, vertexColor: true) };
    }

    // Stepped stand with a crowd beside the start line, on whichever side has room.
    static Node3D Grandstand(Track t, Random rng)
    {
        const float len = 34, depth = 2.2f, step = 1.1f; const int tiers = 5;
        var root = new Node3D();
        Vector2 p0 = t.P[0], tg = t.Tangent(0);
        float near = t.HalfW + Runoff + 3, far = near + tiers * depth;
        foreach (var side in new[] { 1, -1 })
        {
            var n = t.Normal(0) * side;
            bool clear = true;
            foreach (var u in new[] { -len / 2, 0, len / 2 })
                foreach (var d in new[] { near, far })
                    clear &= t.DistTo(p0 + tg * u + n * d) > t.HalfW + Runoff;
            if (!clear) continue;

            var rot = new Basis(Vector3.Up, -n.Angle()); // local +X points away from the track
            var seatMat = Mat(new Color(0.55f, 0.57f, 0.62f));
            var crowd = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new BoxMesh { Size = new(0.45f, 0.8f, 0.45f) } };
            int per = (int)(len / 0.7f);
            crowd.InstanceCount = tiers * per;
            for (int k = 0; k < tiers; k++)
            {
                float hgt = (k + 1) * step, dist = near + (k + 0.5f) * depth;
                root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(depth, hgt, len) }, Basis = rot, Position = V(p0 + n * dist, hgt / 2), MaterialOverride = seatMat });
                for (int c = 0; c < per; c++)
                {
                    var spot = p0 + n * dist + tg * (c * 0.7f - len / 2 + 0.35f + (float)rng.NextDouble() * 0.15f);
                    bool empty = rng.NextDouble() < 0.15;
                    crowd.SetInstanceTransform(c + k * per, new Transform3D(empty ? new Basis().Scaled(Vector3.Zero) : rot, V(spot, hgt + 0.4f)));
                    crowd.SetInstanceColor(c + k * per, Color.FromHsv((float)rng.NextDouble(), 0.6f, 0.9f));
                }
            }
            root.AddChild(new MultiMeshInstance3D { Multimesh = crowd, MaterialOverride = Mat(Colors.White, vertexColor: true) });
            // Back wall and a roof over the top rows.
            var roofMat = Mat(new Color(1, 0.32f, 0.12f));
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(0.4f, tiers * step + 4, len) }, Basis = rot, Position = V(p0 + n * (far + 0.2f), (tiers * step + 4) / 2), MaterialOverride = seatMat });
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(tiers * depth * 0.7f, 0.3f, len + 2) }, Basis = rot, Position = V(p0 + n * (far - tiers * depth * 0.35f), tiers * step + 4), MaterialOverride = roofMat });
            break;
        }
        return root;
    }

    static Node3D Trees(Track t, Random rng)
    {
        const int count = 420;
        var crowns = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 2.4f, Height = 6, RadialSegments = 7 } };
        var trunks = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.4f, Height = 2, RadialSegments = 5 } };
        crowns.InstanceCount = trunks.InstanceCount = count;
        var lo = t.Min - Vector2.One * 90; var size = t.Max - t.Min + Vector2.One * 180;
        for (int i = 0; i < count; i++)
        {
            Vector2 p;
            do p = lo + new Vector2((float)rng.NextDouble() * size.X, (float)rng.NextDouble() * size.Y);
            while (t.DistTo(p) < t.HalfW + Runoff + 4 || p.DistanceTo(t.P[0]) < 45); // clear of barriers and the grandstand
            float s = 0.7f + (float)rng.NextDouble() * 0.9f;
            var basis = new Basis(Vector3.Up, (float)rng.NextDouble() * 6).Scaled(Vector3.One * s);
            trunks.SetInstanceTransform(i, new Transform3D(basis, V(p, s)));
            crowns.SetInstanceTransform(i, new Transform3D(basis, V(p, 5 * s)));
            crowns.SetInstanceColor(i, new Color(0.13f, 0.38f + (float)rng.NextDouble() * 0.2f, 0.2f));
        }
        var root = new Node3D();
        root.AddChild(new MultiMeshInstance3D { Multimesh = crowns, MaterialOverride = Mat(Colors.White, vertexColor: true) });
        root.AddChild(new MultiMeshInstance3D { Multimesh = trunks, MaterialOverride = Mat(new Color(0.35f, 0.24f, 0.15f)) });
        return root;
    }

    static Vector3 V(Vector2 p, float y) => new(p.X, y, p.Y);

    // A band beside the centerline, from lateral offset a to b.
    static void Strip(SurfaceTool st, Track t, float a, float b, float y, Func<int, Color> col)
    {
        for (int i = 0; i < t.N; i++)
        {
            int j = (i + 1) % t.N;
            Vector2 ni = t.Normal(i), nj = t.Normal(j);
            Quad(st, V(t.P[i] + ni * a, y), V(t.P[i] + ni * b, y), V(t.P[j] + nj * b, y), V(t.P[j] + nj * a, y), col(i));
        }
    }

    static void Quad(SurfaceTool st, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
    {
        st.SetColor(col);
        foreach (var v in new[] { a, b, c, a, c, d }) st.AddVertex(v);
    }
}

// An open-wheel racer, nose along +X. Body parts take the state colour; wheels stay dark unless the car is out.
// Animated procedurally from the sim state each frame: wheels roll with distance travelled, front wheels steer,
// the chassis rolls into corners and pitches under throttle and braking.
public class CarModel
{
    const float WheelR = 0.42f, MaxSteer = 0.45f, MaxRoll = 0.07f, MaxPitch = 0.05f;
    static Mesh[] parts;
    static Vector3[] partPos;
    static Mesh wheel, spoke;

    public readonly Node3D Root = new();
    readonly Node3D chassis = new(), front = new();
    readonly MeshInstance3D[] body, wheels = new MeshInstance3D[4], spokes = new MeshInstance3D[4];
    readonly Node3D[] hubs = new Node3D[4];
    Material lastBody, lastWheel;
    Tween pop;
    Vector2 lastPos;
    float spin, lastSpeed, lastClock, roll, pitch;
    bool placed;

    public CarModel()
    {
        if (parts == null)
        {
            parts = new Mesh[]
            {
                new BoxMesh { Size = new(3.4f, 0.45f, 1f) }, new BoxMesh { Size = new(1.3f, 0.3f, 0.55f) },
                new BoxMesh { Size = new(0.5f, 0.08f, 2.1f) }, new BoxMesh { Size = new(0.45f, 0.08f, 1.9f) },
                new BoxMesh { Size = new(0.15f, 0.55f, 0.15f) }, new BoxMesh { Size = new(1.6f, 0.35f, 1.9f) },
                new SphereMesh { Radius = 0.26f, Height = 0.52f },
            };
            partPos = new Vector3[] { new(0, 0.5f, 0), new(2.2f, 0.42f, 0), new(2.8f, 0.22f, 0), new(-1.9f, 1.05f, 0), new(-1.8f, 0.8f, 0), new(-0.2f, 0.45f, 0), new(0.1f, 0.92f, 0) };
            wheel = new CylinderMesh { TopRadius = WheelR, BottomRadius = WheelR, Height = 0.4f, RadialSegments = 12 };
            spoke = new BoxMesh { Size = new(0.62f, 0.42f, 0.12f) }; // pokes out of both tyre faces so the roll is visible
        }
        Root.AddChild(chassis);
        body = new MeshInstance3D[parts.Length];
        for (int i = 0; i < parts.Length; i++) chassis.AddChild(body[i] = new MeshInstance3D { Mesh = parts[i], Position = partPos[i] });
        // hub (steers around Y) -> wheel mesh (spins around the axle, Z)
        for (int i = 0; i < 4; i++)
        {
            hubs[i] = new Node3D { Position = new(i < 2 ? 1.45f : -1.45f, WheelR, i % 2 == 0 ? 0.9f : -0.9f) };
            hubs[i].AddChild(wheels[i] = new MeshInstance3D { Mesh = wheel });
            wheels[i].AddChild(spokes[i] = new MeshInstance3D { Mesh = spoke });
            Root.AddChild(hubs[i]);
        }
    }

    public void Place(Car c)
    {
        Root.Position = new Vector3(c.Pos.X, 0, c.Pos.Y);
        Root.Rotation = new Vector3(0, -c.Heading, 0);

        // Roll by the distance actually covered, so it matches any sim speed and stops on pause.
        if (placed) spin -= (c.Pos - lastPos).Dot(c.Dir) / WheelR;
        lastPos = c.Pos; placed = true;
        spin = Mathf.Wrap(spin, -Mathf.Tau, Mathf.Tau);
        float steer = c.LastSteer * MaxSteer;
        for (int i = 0; i < 4; i++)
        {
            hubs[i].Rotation = new Vector3(0, i < 2 ? -steer : 0, 0);
            wheels[i].Basis = new Basis(Vector3.Back, spin) * Basis.FromEuler(new Vector3(Mathf.Pi / 2, 0, 0));
        }

        // shortcut: fixed-ratio smoothing per frame, so lean settles a bit faster at high FPS; pass delta in if that matters.
        float fast = Mathf.Abs(c.Speed) / Car.MaxSpeed;
        roll = Mathf.Lerp(roll, c.Alive ? -c.LastSteer * fast * MaxRoll : 0, 0.15f);
        float dt = c.Clock - lastClock; // sim time, so pause freezes the pose and 16x doesn't exaggerate it
        if (dt > 0) pitch = Mathf.Lerp(pitch, c.Alive ? Mathf.Clamp((c.Speed - lastSpeed) / dt / Car.Brake, -1, 1) * MaxPitch : 0, 0.15f);
        lastSpeed = c.Speed; lastClock = c.Clock;
        chassis.Rotation = new Vector3(roll, 0, pitch);
    }

    // Quick squash-and-stretch so a new leader is easy to spot.
    void Pop()
    {
        pop?.Kill();
        chassis.Scale = new Vector3(0.85f, 1.5f, 0.85f);
        pop = chassis.CreateTween();
        pop.TweenProperty(chassis, "scale", Vector3.One, 0.45f).SetTrans(Tween.TransitionType.Elastic).SetEase(Tween.EaseType.Out);
    }

    public void Paint(Material bodyMat, Material wheelMat)
    {
        if (bodyMat != lastBody)
        {
            foreach (var m in body) m.MaterialOverride = bodyMat;
            foreach (var m in spokes) m.MaterialOverride = bodyMat;
            // Only the leader and player paints are opaque, so turning opaque means "just took the lead".
            if (bodyMat is BaseMaterial3D { Transparency: BaseMaterial3D.TransparencyEnum.Disabled } && chassis.IsInsideTree()) Pop();
        }
        if (wheelMat != lastWheel) foreach (var m in wheels) m.MaterialOverride = wheelMat;
        lastBody = bodyMat; lastWheel = wheelMat;
    }
}
