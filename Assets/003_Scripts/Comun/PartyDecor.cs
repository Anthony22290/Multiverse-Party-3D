using UnityEngine;

/// <summary>
/// 2026-11-25 · Decorado común para los escenarios más planos (Pintura Loca, Muro Loco, Suelo que se Cae):
/// árboles de juguete, banderines, charcos de pintura y partículas flotantes (chispas, estrellas, burbujas).
/// Todo es decorativo: sin colisiones.
/// </summary>
public static class PartyDecor
{
    public static readonly Color[] Party = { new Color(1f, .4f, .45f), new Color(.35f, .65f, 1f), new Color(1f, .85f, .3f), new Color(.45f, .9f, .5f), new Color(.8f, .5f, 1f), new Color(1f, .6f, .25f) };

    /// <summary>Un disco (cilindro) con colisionador de su forma real (el de cápsula de Unity se vuelve una esfera gigante).</summary>
    public static GameObject Disc(Transform root, string name, Vector3 center, float diameter, float height, Material mat)
    {
        var go = EscapeKit.Shape(PrimitiveType.Cylinder, root, name, center, new Vector3(diameter, height * .5f, diameter), mat, false);
        go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
        return go;
    }

    /// <summary>Un punto del círculo unidad en el suelo (x, 0, z).</summary>
    public static Vector3 XZ(Vector2 v) => new Vector3(v.x, 0f, v.y);

    public static void Tree(Transform root, Vector3 at, float size, System.Random rnd)
    {
        var trunk = EscapeKit.Paint(new Color(.55f, .38f, .25f), .1f);
        Color leafC = Color.Lerp(new Color(.3f, .7f, .35f), new Color(.55f, .85f, .35f), (float)rnd.NextDouble());
        var leaf = EscapeKit.Paint(leafC, .15f);
        EscapeKit.Shape(PrimitiveType.Cylinder, root, "Tronco", at + Vector3.up * 1f * size, new Vector3(.35f, 1f, .35f) * size, trunk, false);
        EscapeKit.Shape(PrimitiveType.Sphere, root, "Copa", at + Vector3.up * 2.4f * size, new Vector3(2.1f, 1.9f, 2.1f) * size, leaf, false);
        EscapeKit.Shape(PrimitiveType.Sphere, root, "Copa", at + new Vector3(.5f, 3.1f, .3f) * size, Vector3.one * 1.3f * size, leaf, false);
    }

    /// <summary>A string of little flags between two points, hanging in a soft curve.</summary>
    public static void Bunting(Transform root, Vector3 a, Vector3 b, int flags, float sag = .6f)
    {
        var rope = EscapeKit.Paint(new Color(.95f, .95f, .95f), .1f);
        var dir = b - a; float len = dir.magnitude;
        var line = EscapeKit.Shape(PrimitiveType.Cylinder, root, "Cuerda", (a + b) * .5f + Vector3.down * sag * .6f, new Vector3(.04f, len * .5f, .04f), rope, false);
        line.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
        var face = Quaternion.LookRotation(Vector3.Cross(dir.normalized, Vector3.up));
        for (int i = 1; i < flags; i++)
        {
            float t = i / (float)flags;
            var p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t)) + Vector3.down * .25f;
            var f = EscapeKit.Shape(PrimitiveType.Cube, root, "Banderín", p, new Vector3(.38f, .38f, .03f), EscapeKit.Paint(Party[i % Party.Length], .2f), false);
            f.transform.rotation = face * Quaternion.Euler(0, 0, 45f);
        }
    }

    /// <summary>A pole for bunting or a beacon.</summary>
    public static void Pole(Transform root, Vector3 at, float height, Color top)
    {
        EscapeKit.Shape(PrimitiveType.Cylinder, root, "Poste", at + Vector3.up * height * .5f, new Vector3(.18f, height * .5f, .18f), EscapeKit.Paint(new Color(.95f, .95f, .97f), .3f), false);
        EscapeKit.Shape(PrimitiveType.Sphere, root, "Remate", at + Vector3.up * height, Vector3.one * .45f, EscapeKit.Glow(top, 1.2f), false);
    }

    /// <summary>Little glowing bits that drift up (or bob) forever: embers, stars, bubbles.</summary>
    public static void Floaters(Transform root, int count, Vector3 center, float radius, float yMin, float yMax, Color[] colors, float size, float speed, bool rise)
    {
        var holder = new GameObject("Partículas decorativas").transform; holder.SetParent(root, false);
        var mats = new Material[colors.Length]; for (int i = 0; i < colors.Length; i++) mats[i] = EscapeKit.Glow(colors[i], 1.6f);
        var rnd = new System.Random(count * 31 + (int)radius);
        for (int i = 0; i < count; i++)
        {
            float a = (float)rnd.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt((float)rnd.NextDouble()) * radius;
            var p = center + new Vector3(Mathf.Cos(a) * r, Mathf.Lerp(yMin, yMax, (float)rnd.NextDouble()), Mathf.Sin(a) * r);
            var go = EscapeKit.Shape(PrimitiveType.Sphere, holder, "Chispa", p, Vector3.one * size * (.6f + (float)rnd.NextDouble() * .8f), mats[i % mats.Length], false);
            go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var f = go.AddComponent<DecorFloater>(); f.yMin = yMin; f.yMax = yMax; f.speed = speed * (.6f + (float)rnd.NextDouble() * .8f); f.rise = rise; f.phase = (float)rnd.NextDouble() * 10f;
        }
    }
}

public sealed class DecorFloater : MonoBehaviour
{
    public float yMin, yMax, speed, phase; public bool rise;
    Vector3 home; float baseScale;
    void Start() { home = transform.position; baseScale = transform.localScale.x; }
    void Update()
    {
        float t = Time.time + phase;
        var p = transform.position;
        if (rise)
        {
            p.y += speed * Time.deltaTime;
            if (p.y > yMax) p.y = yMin;
            p.x = home.x + Mathf.Sin(t * 1.3f) * .4f; p.z = home.z + Mathf.Cos(t * 1.1f) * .4f;
            float k = Mathf.InverseLerp(yMax, yMin, p.y);
            transform.localScale = Vector3.one * baseScale * Mathf.Clamp01(.2f + k);
        }
        else
        {
            p.y = home.y + Mathf.Sin(t * speed) * .5f;
            transform.localScale = Vector3.one * baseScale * (.75f + .25f * Mathf.Sin(t * 3f));
        }
        transform.position = p;
    }
}
