/* =====================================================================
   Ambientazione: prato e campi coltivati, strada rettilinea lungo l'asse Z,
   staccionata, alberi, cespugli, rocce, cascine, balle di fieno, lampioni e paletti
   (nuvole e montagne sono nel cielo, BmwSky.shader). Tutto e' fermo nel mondo, cosi' si vede l'auto muoversi.
   Mondo "infinito" senza caricare nulla: prato e strada seguono l'auto ma il
   loro disegno e' in coordinate mondo (BmwPbr.shader), e gli oggetti rimasti
   piu' di HALF metri indietro vengono spostati davanti (riciclo lungo Z).
   ===================================================================== */
using System.Collections.Generic;
using UnityEngine;

public class BmwWorld
{
    const float HALF = 400f;  // gli oggetti stanno entro +-HALF m dall'auto lungo la strada
    const float Y = -0.05f;   // quota del terreno, appena sotto le ruote (come la strada del C)

    readonly Shader shader;
    readonly Transform root, ground, road;
    readonly List<Transform> props = new List<Transform>();
    readonly Mesh cube, sphere, cylinder, cone;

    public BmwWorld(Shader pbrShader)
    {
        shader = pbrShader;
        root = new GameObject("World").transform;
        cube = PrimitiveMesh(PrimitiveType.Cube);
        sphere = PrimitiveMesh(PrimitiveType.Sphere);
        cylinder = PrimitiveMesh(PrimitiveType.Cylinder);
        cone = MakeCone(12);
        var plane = PrimitiveMesh(PrimitiveType.Plane); // 10x10 m

        // ---- Prato (3 km) e strada (8 m x 2 km, oltre la foschia): la strada vince sul prato con il depth offset ----
        ground = Part(root, plane, Mat(0.30f, 0.42f, 0.16f, rough: 0.95f, surface: 2), Vector3.zero, new Vector3(300f, 1f, 300f));
        var roadMat = Mat(0.22f, 0.20f, 0.18f, rough: 0.9f, surface: 1); // asfalto caldo
        roadMat.SetFloat("_DepthOffset", -1f);
        road = Part(root, plane, roadMat, Vector3.zero, new Vector3(0.8f, 1f, 200f));

        // ---- Materiali ----
        var bark = Mat(0.30f, 0.20f, 0.12f, rough: 0.9f);
        var pine = Mat(0.08f, 0.24f, 0.11f, rough: 0.85f);
        var leafA = Mat(0.20f, 0.40f, 0.12f, rough: 0.85f);
        var leafB = Mat(0.42f, 0.44f, 0.12f, rough: 0.85f);
        var rock = Mat(0.42f, 0.40f, 0.37f, rough: 0.8f);
        var steel = Mat(0.60f, 0.60f, 0.62f, rough: 0.35f, metallic: 0.8f);
        var white = Mat(0.90f, 0.90f, 0.90f, rough: 0.5f);
        var lampGlow = Mat(1f, 0.9f, 0.7f, rough: 0.3f, emissive: new Vector3(1f, 0.8f, 0.55f), emStrength: 2f);
        var reflector = Mat(1f, 0.5f, 0.1f, rough: 0.3f, emissive: new Vector3(1f, 0.45f, 0.1f), emStrength: 1f);
        var birchBark = Mat(0.86f, 0.84f, 0.80f, rough: 0.8f);
        var birchLeaf = Mat(0.48f, 0.60f, 0.20f, rough: 0.85f);
        var bush = Mat(0.17f, 0.33f, 0.10f, rough: 0.9f);
        var wood = Mat(0.45f, 0.32f, 0.19f, rough: 0.85f);
        var wall = Mat(0.86f, 0.80f, 0.68f, rough: 0.9f);
        var roof = Mat(0.55f, 0.20f, 0.14f, rough: 0.7f);
        var door = Mat(0.30f, 0.18f, 0.10f, rough: 0.7f);
        var windowGlow = Mat(0.9f, 0.8f, 0.6f, rough: 0.2f, emissive: new Vector3(1f, 0.78f, 0.45f), emStrength: 0.8f);
        var hay = Mat(0.80f, 0.67f, 0.34f, rough: 0.95f);

        var rnd = new System.Random(42); // stesso paesaggio a ogni avvio
        float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
        float Side() => rnd.Next(2) == 0 ? -1f : 1f;

        // ---- Alberi: fascia ai due lati oltre la staccionata, piu' fitti vicino alla strada ----
        for (int i = 0; i < 320; i++)
        {
            float r = R(0f, 1f);
            var t = Prop("Tree", Side() * (12f + 150f * r * r), R(-HALF, HALF), R(0f, 360f));
            float s = R(0.7f, 1.5f);
            int kind = rnd.Next(5);
            if (kind == 0)
            {   // betulla: tronco bianco sottile + chioma chiara e alta
                Part(t, cylinder, birchBark, new Vector3(0, 2.2f * s, 0), new Vector3(0.22f, 2.2f, 0.22f) * s);
                Part(t, sphere, birchLeaf, new Vector3(0, 5.0f * s, 0), new Vector3(2.6f, 4.2f, 2.6f) * s);
            }
            else if (kind <= 2)
            {   // pino: tronco + due coni
                Part(t, cylinder, bark, new Vector3(0, 1.0f * s, 0), new Vector3(0.35f, 1.0f, 0.35f) * s);
                Part(t, cone, pine, new Vector3(0, 1.4f * s, 0), new Vector3(2.4f, 5.0f, 2.4f) * s);
                Part(t, cone, pine, new Vector3(0, 3.6f * s, 0), new Vector3(1.7f, 3.8f, 1.7f) * s);
            }
            else
            {   // latifoglia: tronco + chioma di sfere
                var leaf = rnd.Next(2) == 0 ? leafA : leafB;
                Part(t, cylinder, bark, new Vector3(0, 1.6f * s, 0), new Vector3(0.4f, 1.6f, 0.4f) * s);
                Part(t, sphere, leaf, new Vector3(0, 4.2f * s, 0), new Vector3(4.2f, 3.6f, 4.2f) * s);
                Part(t, sphere, leaf, new Vector3(1.1f * s, 3.6f * s, 0.4f * s), new Vector3(2.8f, 2.4f, 2.8f) * s);
            }
        }

        // ---- Cespugli: due sfere schiacciate, sparsi vicino alla strada ----
        for (int i = 0; i < 220; i++)
        {
            float r = R(0f, 1f);
            var t = Prop("Bush", Side() * (5.5f + 40f * r * r), R(-HALF, HALF), R(0f, 360f));
            float s = R(0.5f, 1.3f);
            Part(t, sphere, bush, new Vector3(0, 0.35f * s, 0), new Vector3(1.6f, 1.0f, 1.4f) * s);
            Part(t, sphere, bush, new Vector3(0.6f * s, 0.3f * s, 0.3f * s), new Vector3(1.1f, 0.8f, 1.0f) * s);
        }

        // ---- Staccionata di legno a 10 m dal centro: un palo ogni 5 m + due traverse ----
        for (float z = -HALF; z < HALF; z += 5f)
            foreach (float x in new[] { -10f, 10f })
            {
                var t = Prop("Fence", x, z, 0f);
                Part(t, cylinder, wood, new Vector3(0, 0.6f, 0), new Vector3(0.14f, 0.6f, 0.14f));
                Part(t, cube, wood, new Vector3(0, 0.95f, 2.5f), new Vector3(0.06f, 0.10f, 5.0f));
                Part(t, cube, wood, new Vector3(0, 0.55f, 2.5f), new Vector3(0.06f, 0.10f, 5.0f));
            }

        // ---- Cascine nei campi, con la facciata verso la strada e le finestre accese ----
        for (int i = 0; i < 16; i++)
        {
            float side = Side();
            var t = Prop("House", side * R(35f, 170f), R(-HALF, HALF), side * 90f + R(-12f, 12f)); // facciata (-Z locale) verso la strada
            float w = R(8f, 13f), h = R(3.6f, 5f), d = R(6f, 8.5f);
            Part(t, cube, wall, new Vector3(0, h * 0.5f, 0), new Vector3(w, h, d));
            // Tetto a due falde: cubo ruotato di 45 gradi (rombo) dentro un contenitore schiacciato in altezza
            var roofHolder = new GameObject("Roof").transform;
            roofHolder.SetParent(t, false);
            roofHolder.localPosition = new Vector3(0, h, 0);
            roofHolder.localScale = new Vector3(1f, 0.55f, 1f);
            float rs = (d + 0.6f) / Mathf.Sqrt(2f);
            Part(roofHolder, cube, roof, Vector3.zero, new Vector3(w + 0.6f, rs, rs)).localRotation = Quaternion.Euler(45f, 0f, 0f);
            Part(t, cube, roof, new Vector3(w * 0.28f, h + 1.4f, d * 0.12f), new Vector3(0.6f, 1.8f, 0.6f)); // comignolo
            Part(t, cube, door, new Vector3(0, 1.1f, -d * 0.5f - 0.03f), new Vector3(1.1f, 2.2f, 0.08f));
            foreach (float wx in new[] { -0.3f, 0.3f })
                Part(t, cube, windowGlow, new Vector3(wx * w, h * 0.55f, -d * 0.5f - 0.03f), new Vector3(1.2f, 1.1f, 0.06f));
            Part(t, cube, windowGlow, new Vector3(w * 0.5f + 0.03f, h * 0.55f, 0), new Vector3(0.06f, 1.1f, 1.2f));
        }

        // ---- Balle di fieno nei campi: cilindri sdraiati, a gruppi ----
        for (int i = 0; i < 30; i++)
        {
            var t = Prop("Hay", Side() * R(50f, 170f), R(-HALF, HALF), R(0f, 360f));
            int n = 1 + rnd.Next(3);
            for (int k = 0; k < n; k++)
                Part(t, cylinder, hay, new Vector3(k * 1.7f, 0.75f, R(-0.4f, 0.4f)), new Vector3(1.5f, 0.6f, 1.5f)).localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        // ---- Rocce: sfere schiacciate, mezze interrate ----
        for (int i = 0; i < 70; i++)
        {
            var t = Prop("Rock", Side() * R(6f, 120f), R(-HALF, HALF), R(0f, 360f));
            float s = R(0.4f, 1.8f);
            Part(t, sphere, rock, new Vector3(0, 0.15f * s, 0), new Vector3(1.3f, 0.7f, 1.0f) * s);
        }

        // ---- Lampioni ogni 50 m a destra (direzione di marcia +Z), braccio verso la strada ----
        for (float z = -HALF; z < HALF; z += 50f)
        {
            var t = Prop("Lamp", 5f, z, 0f);
            Part(t, cylinder, steel, new Vector3(0, 3.0f, 0), new Vector3(0.16f, 3.0f, 0.16f));
            Part(t, cube, steel, new Vector3(-0.7f, 6.0f, 0), new Vector3(1.4f, 0.08f, 0.08f));
            Part(t, cube, lampGlow, new Vector3(-1.4f, 5.93f, 0), new Vector3(0.6f, 0.1f, 0.25f));
        }

        // ---- Paletti delineatori ogni 25 m su entrambi i lati ----
        for (float z = -HALF; z < HALF; z += 25f)
            foreach (float x in new[] { -4.2f, 4.2f })
            {
                var t = Prop("Post", x, z, 0f);
                Part(t, cylinder, white, new Vector3(0, 0.5f, 0), new Vector3(0.12f, 0.5f, 0.12f));
                Part(t, cube, reflector, new Vector3(0, 0.85f, 0), new Vector3(0.14f, 0.12f, 0.14f));
            }
    }

    // Chiamato ogni frame da BmwM4 dopo aver mosso l'auto
    public void Follow(Vector3 carPos)
    {
        ground.position = new Vector3(carPos.x, Y, carPos.z);
        road.position = new Vector3(0f, Y, carPos.z); // la strada resta su x=0, scorre solo lungo Z
        foreach (var p in props)
        {
            var q = p.position;
            float z = carPos.z - HALF + Mathf.Repeat(q.z - carPos.z + HALF, 2f * HALF); // indietro -> davanti e viceversa
            if (z != q.z) p.position = new Vector3(q.x, q.y, z);
        }
    }

    Transform Prop(string name, float x, float z, float yaw)
    {
        var t = new GameObject(name).transform;
        t.SetParent(root, false);
        t.SetPositionAndRotation(new Vector3(x, Y, z), Quaternion.Euler(0f, yaw, 0f));
        props.Add(t);
        return t;
    }

    static Transform Part(Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale)
    {
        var go = new GameObject(mesh.name, typeof(MeshFilter), typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        return go.transform;
    }

    Material Mat(float r, float g, float b, float rough, float metallic = 0f, int surface = 0,
                 Vector3 emissive = default, float emStrength = 1f)
    {
        var m = new Material(shader) { enableInstancing = true }; // tanti oggetti uguali: poche draw call
        m.SetVector("_BaseColor", new Vector4(r, g, b, 1f));
        m.SetFloat("_Roughness", rough);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Surface", surface);
        m.SetVector("_Emissive", emissive);
        m.SetFloat("_EmStrength", emStrength);
        return m;
    }

    static Mesh PrimitiveMesh(PrimitiveType type)
    {
        var go = GameObject.CreatePrimitive(type);
        var mesh = go.GetComponent<MeshFilter>().sharedMesh;
        Object.Destroy(go);
        return mesh;
    }

    // Cono: base raggio 1 a y=0, punta a y=1 (Unity non ha un cono tra le primitive)
    static Mesh MakeCone(int segments)
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var tris = new List<int>();
        for (int i = 0; i < segments; i++)
        {
            float a0 = i * 2f * Mathf.PI / segments, a1 = (i + 1) * 2f * Mathf.PI / segments, am = (a0 + a1) * 0.5f;
            int b = verts.Count;
            verts.Add(new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)));
            verts.Add(Vector3.up);
            verts.Add(new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1)));
            normals.Add(new Vector3(Mathf.Cos(a0), 1f, Mathf.Sin(a0)).normalized);
            normals.Add(new Vector3(Mathf.Cos(am), 1f, Mathf.Sin(am)).normalized);
            normals.Add(new Vector3(Mathf.Cos(a1), 1f, Mathf.Sin(a1)).normalized);
            tris.Add(b); tris.Add(b + 1); tris.Add(b + 2); // senso orario visto da fuori = faccia frontale in Unity
        }
        var mesh = new Mesh { name = "Cone" };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
