#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Constructor procedural de mallas esqueléticas estilizadas low-poly con pesos de huesos,
/// UV mapeadas en el atlas 4x4 (para patrones de tela) y BlendShapes de moldeado en vivo.
/// </summary>
public sealed class CharacterMeshBuilder
{
    public enum MoldRole
    {
        Body,       // Solo responde a Fornido
        GarmentHem, // Torso/abrigo/túnica: responde a Fornido, Cenido, Ancho, Largo, Vuelo, Hombreras, Cuello
        Sleeve,     // Mangas, bolsillos y detalles de torso: responde a Fornido, Cenido, Ancho, Hombreras (sin Largo/Vuelo)
        Shoulder,   // Responde a Fornido, Hombreras, Ancho, Cenido
        Waist,      // Responde a Fornido, Cenido, Ancho, Largo, Vuelo
        Pants,      // Responde a Fornido, Cenido, Ancho, Largo
        Footwear,   // Responde a Volumen, Ancho
        Cape,       // Responde a CapaLarga, Vuelo, Ancho, Hombreras
        Hat,        // Responde a Volumen (escala de sombrero)
        Accessory,  // Responde a Volumen
    }

    public static readonly Dictionary<string, int> Cells = new()
    {
        ["skin"] = 0, ["skin_shade"] = 1, ["dark"] = 2, ["white"] = 3,
        ["hair"] = 4, ["primary"] = 5, ["secondary"] = 6, ["accent"] = 7,
        ["leather"] = 8, ["metal"] = 9, ["metal_dark"] = 10, ["wood"] = 11,
        ["gold"] = 12, ["boots"] = 13, ["cheek"] = 14, ["magic"] = 15,
    };

    struct VertexInfo
    {
        public Vector3 pos;
        public Vector3 normal;
        public Vector2 uv;
        public BoneWeight bw;
        public Vector3 partCenter;
        public float vLocal;      // 0 abajo .. 1 arriba en la subpieza
        public float yWorld;
        public MoldRole role;
        public bool lockBottom;
    }

    readonly List<VertexInfo> verts = new();
    readonly List<int> tris = new();
    readonly Dictionary<string, int> boneMap;
    readonly Func<Vector3, BoneWeight> autoWeight;
    public Func<Vector3, BoneWeight> torsoWeight;

    public CharacterMeshBuilder(Dictionary<string, int> boneMap, Func<Vector3, BoneWeight> autoWeight, Func<Vector3, BoneWeight> torsoWeight = null)
    {
        this.boneMap = boneMap;
        this.autoWeight = autoWeight;
        this.torsoWeight = torsoWeight ?? autoWeight;
    }

    BoneWeight ResolveWeight(Vector3 wp, string bone, MoldRole role)
    {
        if (bone != null) return Rigid(BoneIdx(bone));
        if (role == MoldRole.GarmentHem || role == MoldRole.Cape || role == MoldRole.Waist) return torsoWeight(wp);
        return autoWeight(wp);
    }

    public int BoneIdx(string name) => boneMap.TryGetValue(name, out int idx) ? idx : 0;

    static BoneWeight Rigid(int bone) => new() { boneIndex0 = bone, weight0 = 1f };

    public static BoneWeight Blend2(int b0, float w0, int b1, float w1)
    {
        float sum = w0 + w1;
        if (sum <= 1e-5f) return Rigid(b0);
        return new BoneWeight { boneIndex0 = b0, weight0 = w0 / sum, boneIndex1 = b1, weight1 = w1 / sum };
    }

    static Vector2 CellUV(int cell, float u01, float v01)
    {
        float cx = (cell % 4) * 0.25f;
        float cy = (cell / 4) * 0.25f;
        float u = cx + Mathf.Lerp(0.03f, 0.22f, Mathf.Repeat(u01, 1f));
        float v = cy + Mathf.Lerp(0.03f, 0.22f, Mathf.Clamp01(v01));
        return new Vector2(u, v);
    }

    /// <summary>Superelipsoide suave/biselado orientado hacia afuera. soft: 0.15 = caja biselada, 1.0 = esfera/elipsoide.</summary>
    public void SuperBox(
        string cell, Vector3 center, Vector3 size,
        float soft = 0.55f, Vector2? taperBottom = null, Vector2? taperTop = null,
        Vector3 euler = default, string bone = null, MoldRole role = MoldRole.Body,
        int uSeg = 16, int vSeg = 10, bool lockBottom = false)
    {
        int cellIdx = Cells[cell];
        Quaternion rot = euler == default ? Quaternion.identity : Quaternion.Euler(euler);
        Vector3 half = size * 0.5f;
        float e = Mathf.Lerp(0.18f, 0.96f, Mathf.Clamp01(soft));

        int baseIdx = verts.Count;
        var grid = new int[vSeg + 1, uSeg + 1];

        for (int iv = 0; iv <= vSeg; iv++)
        {
            float fv = iv / (float)vSeg;
            float phi = (fv - 0.5f) * Mathf.PI;
            float cp = Mathf.Cos(phi);
            float sp = Mathf.Sin(phi);

            for (int iu = 0; iu <= uSeg; iu++)
            {
                float fu = iu / (float)uSeg;
                float theta = fu * Mathf.PI * 2f;
                float nx = cp * Mathf.Cos(theta);
                float ny = sp;
                float nz = cp * Mathf.Sin(theta);

                Vector3 q = new(
                    Mathf.Sign(nx) * Mathf.Pow(Mathf.Abs(nx), e),
                    Mathf.Sign(ny) * Mathf.Pow(Mathf.Abs(ny), e),
                    Mathf.Sign(nz) * Mathf.Pow(Mathf.Abs(nz), e));

                if (taperBottom.HasValue && q.y < 0f)
                {
                    float k = Mathf.Clamp01(-q.y);
                    q.x *= Mathf.Lerp(1f, taperBottom.Value.x, k);
                    q.z *= Mathf.Lerp(1f, taperBottom.Value.y, k);
                }
                if (taperTop.HasValue && q.y > 0f)
                {
                    float k = Mathf.Clamp01(q.y);
                    q.x *= Mathf.Lerp(1f, taperTop.Value.x, k);
                    q.z *= Mathf.Lerp(1f, taperTop.Value.y, k);
                }

                Vector3 local = new(q.x * half.x, q.y * half.y, q.z * half.z);
                Vector3 wp = center + rot * local;
                Vector3 wn = (rot * new Vector3(nx / Mathf.Max(0.01f, half.x), ny / Mathf.Max(0.01f, half.y), nz / Mathf.Max(0.01f, half.z))).normalized;
                BoneWeight bw = ResolveWeight(wp, bone, role);

                grid[iv, iu] = verts.Count;
                verts.Add(new VertexInfo
                {
                    pos = wp,
                    normal = wn,
                    uv = CellUV(cellIdx, fu, fv),
                    bw = bw,
                    partCenter = center,
                    vLocal = fv,
                    yWorld = wp.y,
                    role = role,
                    lockBottom = lockBottom
                });
            }
        }

        AddGridTriangles(grid, vSeg, uSeg, center);
    }

    /// <summary>Tubo / vestido / falda / pantalón / capa perfilado por anillos (y, rx, rz, centerOffset).</summary>
    public void Loft(
        string cell, (float y, float rx, float rz, Vector3 off)[] rings,
        bool capBottom = true, bool capTop = true,
        string bone = null, MoldRole role = MoldRole.GarmentHem,
        int uSeg = 18, bool lockBottom = false)
    {
        if (rings == null || rings.Length < 2) return;
        int cellIdx = Cells[cell];
        int vSeg = rings.Length - 1;
        var grid = new int[vSeg + 1, uSeg + 1];
        Vector3 avgCenter = Vector3.zero;
        foreach (var r in rings) avgCenter += new Vector3(r.off.x, r.y + r.off.y, r.off.z);
        avgCenter /= rings.Length;

        for (int iv = 0; iv <= vSeg; iv++)
        {
            var ring = rings[iv];
            float fv = iv / (float)vSeg;
            for (int iu = 0; iu <= uSeg; iu++)
            {
                float fu = iu / (float)uSeg;
                float a = fu * Mathf.PI * 2f;
                Vector3 wp = new(ring.off.x + Mathf.Cos(a) * ring.rx, ring.y + ring.off.y, ring.off.z + Mathf.Sin(a) * ring.rz);
                Vector3 wn = new Vector3(Mathf.Cos(a) / Mathf.Max(0.01f, ring.rx), 0f, Mathf.Sin(a) / Mathf.Max(0.01f, ring.rz)).normalized;
                BoneWeight bw = ResolveWeight(wp, bone, role);
                grid[iv, iu] = verts.Count;
                verts.Add(new VertexInfo
                {
                    pos = wp,
                    normal = wn,
                    uv = CellUV(cellIdx, fu, fv),
                    bw = bw,
                    partCenter = avgCenter,
                    vLocal = fv,
                    yWorld = wp.y,
                    role = role,
                    lockBottom = lockBottom
                });
            }
        }

        AddGridTriangles(grid, vSeg, uSeg, avgCenter);

        if (capBottom && (rings[0].rx > 0.002f || rings[0].rz > 0.002f))
        {
            var r0 = rings[0];
            Vector3 bc = new(r0.off.x, r0.y + r0.off.y, r0.off.z);
            AddCap(cellIdx, bc, r0.rx, r0.rz, uSeg, Vector3.down, 0f, bone, role, avgCenter, lockBottom);
        }
        if (capTop && (rings[vSeg].rx > 0.002f || rings[vSeg].rz > 0.002f))
        {
            var rt = rings[vSeg];
            Vector3 tc = new(rt.off.x, rt.y + rt.off.y, rt.off.z);
            AddCap(cellIdx, tc, rt.rx, rt.rz, uSeg, Vector3.up, 1f, bone, role, avgCenter, lockBottom);
        }
    }

    public void Cylinder(
        string cell, Vector3 p0, Vector3 p1, float r0, float r1,
        string bone = null, MoldRole role = MoldRole.Body, int uSeg = 14, bool capEnds = true,
        float vMin = 0f, float vMax = 1f)
    {
        Vector3 dir = p1 - p0;
        float len = dir.magnitude;
        if (len < 1e-4f) return;
        Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir / len);
        int cellIdx = Cells[cell];
        Vector3 mid = (p0 + p1) * 0.5f;

        var grid = new int[2, uSeg + 1];
        for (int iv = 0; iv <= 1; iv++)
        {
            float y = iv == 0 ? 0f : len;
            float r = iv == 0 ? r0 : r1;
            float vTex = Mathf.Lerp(vMin, vMax, iv);
            for (int iu = 0; iu <= uSeg; iu++)
            {
                float fu = iu / (float)uSeg;
                float a = fu * Mathf.PI * 2f;
                Vector3 lp = new(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                Vector3 wp = p0 + rot * lp;
                Vector3 wn = (rot * new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a))).normalized;
                BoneWeight bw = ResolveWeight(wp, bone, role);
                grid[iv, iu] = verts.Count;
                verts.Add(new VertexInfo
                {
                    pos = wp,
                    normal = wn,
                    uv = CellUV(cellIdx, fu, vTex),
                    bw = bw,
                    partCenter = mid,
                    vLocal = iv,
                    yWorld = wp.y,
                    role = role
                });
            }
        }
        AddGridTriangles(grid, 1, uSeg, mid);

        if (capEnds)
        {
            if (r0 > 0.002f) AddOrientedCap(cellIdx, p0, rot, r0, uSeg, -dir.normalized, vMin, bone, role, mid);
            if (r1 > 0.002f) AddOrientedCap(cellIdx, p1, rot, r1, uSeg, dir.normalized, vMax, bone, role, mid);
        }
    }

    public void Torus(
        string cell, Vector3 center, float majorR, float tubeR,
        Vector3 euler = default, string bone = null, MoldRole role = MoldRole.Waist,
        int uSeg = 20, int vSeg = 10)
    {
        int cellIdx = Cells[cell];
        Quaternion rot = euler == default ? Quaternion.identity : Quaternion.Euler(euler);
        var grid = new int[vSeg + 1, uSeg + 1];

        for (int iv = 0; iv <= vSeg; iv++)
        {
            float fv = iv / (float)vSeg;
            float b = fv * Mathf.PI * 2f;
            for (int iu = 0; iu <= uSeg; iu++)
            {
                float fu = iu / (float)uSeg;
                float a = fu * Mathf.PI * 2f;
                Vector3 radial = new(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 local = radial * (majorR + Mathf.Cos(b) * tubeR) + Vector3.up * (Mathf.Sin(b) * tubeR);
                Vector3 wn = (rot * (radial * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b))).normalized;
                Vector3 wp = center + rot * local;
                BoneWeight bw = ResolveWeight(wp, bone, role);
                grid[iv, iu] = verts.Count;
                verts.Add(new VertexInfo
                {
                    pos = wp,
                    normal = wn,
                    uv = CellUV(cellIdx, fu, fv),
                    bw = bw,
                    partCenter = center,
                    vLocal = 0.5f + 0.5f * Mathf.Sin(b),
                    yWorld = wp.y,
                    role = role
                });
            }
        }

        // Orientación por normal en cada quad (torus no es convexo hacia un único punto central)
        for (int iv = 0; iv < vSeg; iv++)
        {
            for (int iu = 0; iu < uSeg; iu++)
            {
                int i00 = grid[iv, iu], i10 = grid[iv, iu + 1], i01 = grid[iv + 1, iu], i11 = grid[iv + 1, iu + 1];
                Vector3 nAvg = (verts[i00].normal + verts[i10].normal + verts[i01].normal + verts[i11].normal).normalized;
                EmitTriOriented(i00, i01, i11, nAvg);
                EmitTriOriented(i00, i11, i10, nAvg);
            }
        }
    }

    /// <summary>Capa o panel curvo con grosor en la espalda.</summary>
    public void CapePanel(
        string cell, float topY, float botY, float topW, float botW, float zBack,
        float curve, float thickness = 0.032f, string bone = null, MoldRole role = MoldRole.Cape)
    {
        int cellIdx = Cells[cell];
        int rows = 7, cols = 6;
        var front = new int[rows + 1, cols + 1];
        var back = new int[rows + 1, cols + 1];
        Vector3 mid = new(0f, (topY + botY) * 0.5f, zBack - curve * 0.5f);

        for (int r = 0; r <= rows; r++)
        {
            float fv = r / (float)rows; // 0 = abajo, 1 = arriba
            float y = Mathf.Lerp(botY, topY, fv);
            float w = Mathf.Lerp(botW, topW, fv);
            float archZ = zBack - (1f - fv) * curve;
            for (int c = 0; c <= cols; c++)
            {
                float fu = c / (float)cols; // 0 = izq, 1 = der
                float x = (fu - 0.5f) * w;
                float wrapZ = Mathf.Pow(Mathf.Abs(fu - 0.5f) * 2f, 2f) * 0.08f;
                Vector3 pOut = new(x, y, archZ + wrapZ);
                Vector3 pIn = pOut + new Vector3(0f, 0f, thickness);
                BoneWeight bw = ResolveWeight(pOut, bone, role);

                back[r, c] = verts.Count;
                verts.Add(new VertexInfo { pos = pOut, normal = Vector3.back, uv = CellUV(cellIdx, fu, fv), bw = bw, partCenter = mid, vLocal = fv, yWorld = y, role = role });

                front[r, c] = verts.Count;
                verts.Add(new VertexInfo { pos = pIn, normal = Vector3.forward, uv = CellUV(cellIdx, fu, fv), bw = bw, partCenter = mid, vLocal = fv, yWorld = y, role = role });
            }
        }

        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < cols; c++)
            {
                EmitTriOriented(back[r, c], back[r + 1, c], back[r + 1, c + 1], Vector3.back);
                EmitTriOriented(back[r, c], back[r + 1, c + 1], back[r, c + 1], Vector3.back);

                EmitTriOriented(front[r, c], front[r + 1, c + 1], front[r + 1, c], Vector3.forward);
                EmitTriOriented(front[r, c], front[r, c + 1], front[r + 1, c + 1], Vector3.forward);
            }
        }
        // Bordes laterales, superior e inferior
        for (int r = 0; r < rows; r++)
        {
            EmitTriOriented(back[r, 0], front[r, 0], front[r + 1, 0], Vector3.left);
            EmitTriOriented(back[r, 0], front[r + 1, 0], back[r + 1, 0], Vector3.left);
            EmitTriOriented(back[r, cols], back[r + 1, cols], front[r + 1, cols], Vector3.right);
            EmitTriOriented(back[r, cols], front[r + 1, cols], front[r, cols], Vector3.right);
        }
        for (int c = 0; c < cols; c++)
        {
            EmitTriOriented(back[0, c], back[0, c + 1], front[0, c + 1], Vector3.down);
            EmitTriOriented(back[0, c], front[0, c + 1], front[0, c], Vector3.down);
            EmitTriOriented(back[rows, c], front[rows, c], front[rows, c + 1], Vector3.up);
            EmitTriOriented(back[rows, c], front[rows, c + 1], back[rows, c + 1], Vector3.up);
        }
    }

    void AddCap(int cellIdx, Vector3 center, float rx, float rz, int uSeg, Vector3 outDir, float vLocal, string bone, MoldRole role, Vector3 partCenter, bool lockBottom)
    {
        int cIdx = verts.Count;
        verts.Add(new VertexInfo
        {
            pos = center,
            normal = outDir,
            uv = CellUV(cellIdx, 0.5f, vLocal),
            bw = bone != null ? Rigid(BoneIdx(bone)) : autoWeight(center),
            partCenter = partCenter,
            vLocal = vLocal,
            yWorld = center.y,
            role = role,
            lockBottom = lockBottom
        });
        int[] rim = new int[uSeg + 1];
        for (int iu = 0; iu <= uSeg; iu++)
        {
            float fu = iu / (float)uSeg;
            float a = fu * Mathf.PI * 2f;
            Vector3 wp = center + new Vector3(Mathf.Cos(a) * rx, 0f, Mathf.Sin(a) * rz);
            rim[iu] = verts.Count;
            verts.Add(new VertexInfo
            {
                pos = wp,
                normal = outDir,
                uv = CellUV(cellIdx, fu, vLocal),
                bw = bone != null ? Rigid(BoneIdx(bone)) : autoWeight(wp),
                partCenter = partCenter,
                vLocal = vLocal,
                yWorld = wp.y,
                role = role,
                lockBottom = lockBottom
            });
        }
        for (int iu = 0; iu < uSeg; iu++)
            EmitTriOriented(cIdx, rim[iu], rim[iu + 1], outDir);
    }

    void AddOrientedCap(int cellIdx, Vector3 center, Quaternion rot, float r, int uSeg, Vector3 outDir, float vLocal, string bone, MoldRole role, Vector3 partCenter)
    {
        int cIdx = verts.Count;
        verts.Add(new VertexInfo
        {
            pos = center,
            normal = outDir,
            uv = CellUV(cellIdx, 0.5f, vLocal),
            bw = bone != null ? Rigid(BoneIdx(bone)) : autoWeight(center),
            partCenter = partCenter,
            vLocal = vLocal,
            yWorld = center.y,
            role = role
        });
        int[] rim = new int[uSeg + 1];
        for (int iu = 0; iu <= uSeg; iu++)
        {
            float fu = iu / (float)uSeg;
            float a = fu * Mathf.PI * 2f;
            Vector3 wp = center + rot * new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
            rim[iu] = verts.Count;
            verts.Add(new VertexInfo
            {
                pos = wp,
                normal = outDir,
                uv = CellUV(cellIdx, fu, vLocal),
                bw = bone != null ? Rigid(BoneIdx(bone)) : autoWeight(wp),
                partCenter = partCenter,
                vLocal = vLocal,
                yWorld = wp.y,
                role = role
            });
        }
        for (int iu = 0; iu < uSeg; iu++)
            EmitTriOriented(cIdx, rim[iu], rim[iu + 1], outDir);
    }

    void AddGridTriangles(int[,] grid, int vSeg, int uSeg, Vector3 inside)
    {
        for (int iv = 0; iv < vSeg; iv++)
        {
            for (int iu = 0; iu < uSeg; iu++)
            {
                int i00 = grid[iv, iu], i10 = grid[iv, iu + 1], i01 = grid[iv + 1, iu], i11 = grid[iv + 1, iu + 1];
                EmitTriOutward(i00, i01, i11, inside);
                EmitTriOutward(i00, i11, i10, inside);
            }
        }
    }

    void EmitTriOutward(int a, int b, int c, Vector3 inside)
    {
        Vector3 pa = verts[a].pos, pb = verts[b].pos, pc = verts[c].pos;
        Vector3 n = Vector3.Cross(pb - pa, pc - pa);
        if (n.sqrMagnitude < 1e-12f) return;
        Vector3 centroid = (pa + pb + pc) / 3f;
        if (Vector3.Dot(n, centroid - inside) >= 0f) { tris.Add(a); tris.Add(b); tris.Add(c); }
        else { tris.Add(a); tris.Add(c); tris.Add(b); }
    }

    void EmitTriOriented(int a, int b, int c, Vector3 wantDir)
    {
        Vector3 pa = verts[a].pos, pb = verts[b].pos, pc = verts[c].pos;
        Vector3 n = Vector3.Cross(pb - pa, pc - pa);
        if (n.sqrMagnitude < 1e-12f) return;
        if (Vector3.Dot(n, wantDir) >= 0f) { tris.Add(a); tris.Add(b); tris.Add(c); }
        else { tris.Add(a); tris.Add(c); tris.Add(b); }
    }

    public Mesh BuildMesh(string meshName, Matrix4x4[] bindposes, float hipY, float chestY, float neckY)
    {
        var mesh = new Mesh { name = meshName };
        int n = verts.Count;
        var pos = new Vector3[n];
        var uv = new Vector2[n];
        var bws = new BoneWeight[n];
        for (int i = 0; i < n; i++)
        {
            pos[i] = verts[i].pos;
            uv[i] = verts[i].uv;
            bws[i] = verts[i].bw;
        }
        mesh.vertices = pos;
        mesh.uv = uv;
        mesh.triangles = tris.ToArray();
        mesh.boneWeights = bws;
        mesh.bindposes = bindposes;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();

        // Generar BlendShapes de moldeado en vivo coherentes con el rol de cada subpieza
        AddMoldShapes(mesh, hipY, chestY, neckY);
        return mesh;
    }

    void AddMoldShapes(Mesh mesh, float hipY, float chestY, float neckY)
    {
        int n = verts.Count;
        if (n == 0) return;

        var dFornido = new Vector3[n];
        var dCenido = new Vector3[n];
        var dAncho = new Vector3[n];
        var dLargo = new Vector3[n];
        var dVuelo = new Vector3[n];
        var dHombreras = new Vector3[n];
        var dCuello = new Vector3[n];
        var dCapaLarga = new Vector3[n];
        var dVolumen = new Vector3[n];

        bool anyFornido = false, anyCenido = false, anyAncho = false, anyLargo = false,
             anyVuelo = false, anyHombreras = false, anyCuello = false, anyCapa = false, anyVol = false;

        for (int i = 0; i < n; i++)
        {
            var v = verts[i];
            Vector3 p = v.pos;
            Vector3 norm = v.normal.sqrMagnitude > 0.001f ? v.normal.normalized : Vector3.up;
            Vector3 radXZ = new Vector3(p.x, 0f, p.z);
            float radLen = radXZ.magnitude;
            Vector3 dirXZ = radLen > 0.005f ? radXZ / radLen : Vector3.forward;

            // Zona del torso/hombros para Fornido (concentricamente en extremidades, radial en torso)
            float torsoBand = Mathf.Clamp01(1f - Mathf.Abs(p.y - chestY) / Mathf.Max(0.25f, neckY - hipY + 0.15f));
            float aboveHead = Mathf.Clamp01((neckY + 0.06f - p.y) * 8f);
            float bodyBand = Mathf.Max(torsoBand, Mathf.Clamp01(1f - Mathf.Abs(p.y - hipY) * 2.2f) * 0.6f) * aboveHead;

            if (v.role == MoldRole.GarmentHem || v.role == MoldRole.Waist)
            {
                if (bodyBand > 0.01f && radLen > 0.01f)
                {
                    dFornido[i] = new Vector3(dirXZ.x * 0.085f, 0f, dirXZ.z * 0.065f) * bodyBand;
                    anyFornido = true;
                }
            }
            else if (v.role == MoldRole.Body)
            {
                // Torso (Chest/Hips) se ensancha desde el centro; brazos/piernas se engrosan concéntricamente para no salirse de las mangas
                bool isTorsoVert = v.bw.boneIndex0 == BoneIdx("Chest") || v.bw.boneIndex0 == BoneIdx("Hips");
                if (isTorsoVert && bodyBand > 0.01f && radLen > 0.01f)
                {
                    dFornido[i] = new Vector3(dirXZ.x * 0.085f, 0f, dirXZ.z * 0.065f) * bodyBand;
                    anyFornido = true;
                }
                else if (!isTorsoVert && p.y < neckY + 0.02f)
                {
                    dFornido[i] = norm * 0.014f;
                    anyFornido = true;
                }
            }
            else if (v.role == MoldRole.Sleeve || v.role == MoldRole.Pants)
            {
                bool isPelvis = v.bw.boneIndex0 == BoneIdx("Hips") || v.bw.boneIndex0 == BoneIdx("Chest");
                if (isPelvis && bodyBand > 0.01f && radLen > 0.01f)
                    dFornido[i] = new Vector3(dirXZ.x * 0.085f, 0f, dirXZ.z * 0.065f) * bodyBand;
                else
                    dFornido[i] = norm * 0.020f;
                anyFornido = true;
            }
            else if (v.role == MoldRole.Shoulder)
            {
                dFornido[i] = norm * 0.026f + new Vector3(Mathf.Sign(p.x) * 0.045f, 0f, 0f);
                anyFornido = true;
            }

            // Cenido / Ancho (holgura de tela)
            if (v.role == MoldRole.Body)
            {
                if (radLen > 0.01f && p.y < neckY + 0.02f)
                {
                    dCenido[i] = -norm * 0.012f;
                    anyCenido = true;
                }
            }
            else if (v.role == MoldRole.GarmentHem || v.role == MoldRole.Sleeve || v.role == MoldRole.Waist || v.role == MoldRole.Pants || v.role == MoldRole.Shoulder)
            {
                dCenido[i] = -norm * 0.008f;
                dAncho[i] = norm * 0.055f;
                anyCenido = true;
                anyAncho = true;
            }
            else if (v.role == MoldRole.Footwear)
            {
                dAncho[i] = norm * 0.022f;
                anyAncho = true;
            }

            // Largo (extiende parte baja del torso/túnica, faldas y pantalones)
            if (v.role == MoldRole.GarmentHem || v.role == MoldRole.Waist)
            {
                float hemFactor = Mathf.Clamp01(1f - v.vLocal * 1.4f);
                if (hemFactor > 0.01f)
                {
                    dLargo[i] = Vector3.down * (0.28f * hemFactor);
                    anyLargo = true;
                }
            }
            else if (v.role == MoldRole.Pants && !v.lockBottom)
            {
                float hemFactor = Mathf.Clamp01(1f - v.vLocal * 1.6f);
                if (hemFactor > 0.01f)
                {
                    dLargo[i] = Vector3.down * (0.10f * hemFactor);
                    anyLargo = true;
                }
            }

            // Vuelo (campana en bajos de torso/túnica, falda y capa — nunca en mangas!)
            if (v.role == MoldRole.GarmentHem || v.role == MoldRole.Waist)
            {
                float hemFactor = Mathf.Pow(Mathf.Clamp01(1f - v.vLocal * 1.25f), 1.3f);
                if (hemFactor > 0.01f && radLen > 0.01f)
                {
                    dVuelo[i] = dirXZ * (0.17f * hemFactor) + Vector3.up * (0.02f * hemFactor);
                    anyVuelo = true;
                }
            }
            else if (v.role == MoldRole.Cape)
            {
                float hemFactor = Mathf.Pow(Mathf.Clamp01(1f - v.vLocal), 1.15f);
                dVuelo[i] = new Vector3(Mathf.Sign(p.x) * 0.16f * hemFactor, 0f, -0.14f * hemFactor);
                anyVuelo = true;
            }

            // Hombreras (expande hombreras concéntricamente y parte alta del torso; no desplaza mangas)
            if (v.role == MoldRole.Shoulder)
            {
                Vector3 outDir = (p - v.partCenter);
                if (outDir.sqrMagnitude > 1e-5f)
                {
                    dHombreras[i] = outDir.normalized * 0.075f + Vector3.up * 0.035f;
                    anyHombreras = true;
                }
            }
            else if (v.role == MoldRole.GarmentHem)
            {
                float shoulderMask = Mathf.Clamp01((p.y - chestY) / Mathf.Max(0.1f, neckY - chestY)) * Mathf.Clamp01(Mathf.Abs(p.x) * 3.5f);
                if (shoulderMask > 0.01f)
                {
                    dHombreras[i] = (Vector3.right * Mathf.Sign(p.x) * 0.06f + Vector3.up * 0.03f) * shoulderMask;
                    anyHombreras = true;
                }
            }

            // Cuello alto
            if (v.role == MoldRole.GarmentHem)
            {
                float collarMask = Mathf.Clamp01((p.y - (neckY - 0.10f)) * 7f) * Mathf.Clamp01(1f - Mathf.Abs(p.x) * 2.2f);
                if (collarMask > 0.01f)
                {
                    dCuello[i] = (Vector3.up * 0.12f + dirXZ * 0.04f) * collarMask;
                    anyCuello = true;
                }
            }

            // Capa larga
            if (v.role == MoldRole.Cape)
            {
                float tailFactor = Mathf.Clamp01(1f - v.vLocal);
                dCapaLarga[i] = new Vector3(0f, -0.38f * tailFactor, -0.10f * tailFactor);
                anyCapa = true;
            }

            // Volumen accesorios / sombrero / calzado
            if (v.role == MoldRole.Hat || v.role == MoldRole.Footwear || v.role == MoldRole.Accessory)
            {
                dVolumen[i] = (p - v.partCenter) * 0.34f;
                anyVol = true;
            }
        }

        if (anyFornido) mesh.AddBlendShapeFrame("Fornido", 100f, dFornido, null, null);
        if (anyCenido) mesh.AddBlendShapeFrame("Cenido", 100f, dCenido, null, null);
        if (anyAncho) mesh.AddBlendShapeFrame("Ancho", 100f, dAncho, null, null);
        if (anyLargo) mesh.AddBlendShapeFrame("Largo", 100f, dLargo, null, null);
        if (anyVuelo) mesh.AddBlendShapeFrame("Vuelo", 100f, dVuelo, null, null);
        if (anyHombreras) mesh.AddBlendShapeFrame("Hombreras", 100f, dHombreras, null, null);
        if (anyCuello) mesh.AddBlendShapeFrame("Cuello", 100f, dCuello, null, null);
        if (anyCapa) mesh.AddBlendShapeFrame("CapaLarga", 100f, dCapaLarga, null, null);
        if (anyVol) mesh.AddBlendShapeFrame("Volumen", 100f, dVolumen, null, null);
    }
}
#endif
