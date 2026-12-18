/* =====================================================================
   Ambientazione: prato, strada rettilinea lungo l'asse Z, alberi, rocce,
   lampioni e paletti. Tutto e' fermo nel mondo, cosi' si vede l'auto muoversi.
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

        var rnd = new System.Random(42); // stesso paesaggio a ogni avvio
        float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
        float Side() => rnd.Next(2) == 0 ? -1f : 1f;

        // ---- Alberi: fascia ai due lati, piu' fitti vicino alla strada ----
        for (int i = 0; i < 280; i++)
        {
            float r = R(0f, 1f);
            var t = Prop("Tree", Side() * (9f + 150f * r * r), R(-HALF, HALF), R(0f, 360f));
            float s = R(0.7f, 1.4f);
            if (rnd.Next(2) == 0)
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
            q.z = carPos.z - HALF + Mathf.Repeat(q.z - carPos.z + HALF, 2f * HALF); // indietro -> davanti e viceversa
            p.position = q;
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
