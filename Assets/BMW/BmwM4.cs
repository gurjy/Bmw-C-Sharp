/* =====================================================================
   BMW M4 2021 - PBR + Tramonto Dinamico + Strada + Fisica Auto
   Porting Unity di main.c (raylib). Va sulla camera della scena BmwM4.unity.
   Unity e' left-handed (glTFast specchia la X rispetto a raylib/glTF):
   per questo yaw e alcuni segni del mouse sono invertiti rispetto al C.
   ===================================================================== */
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Camera))]
public class BmwM4 : MonoBehaviour
{
    enum CamMode { Orbital, Follow, Cockpit, Free }

    public GameObject carPrefab; // bmw_m4.glb importato da glTFast
    public Shader pbrShader;
    public Shader skyShader;

    static readonly Color32[] PAINT_OPTS =
    {
        new Color32( 25,  25,  28, 255), // 1: Nero Carbonio
        new Color32( 30,  60, 140, 255), // 2: Blu Marina Bay (default)
        new Color32(185, 165, 140, 255), // 3: Argento Frozen
        new Color32(150,  25,  35, 255), // 4: Rosso San Marino
        new Color32(240, 140,  50, 255), // 5: Arancio Tramonto
    };
    static readonly string[] MODE_STR = { "ORBITAL", "FOLLOW", "PRIMA PERSONA", "FREE FLY" };

    const float MAX_SPEED = 35f, ACCEL = 12f, BRAKE = 20f;
    // DRAG_COEFF e' gia' diviso per la massa: ACCEL = DRAG_COEFF * v^2 a ~35 m/s (126 km/h).
    // Nel C era 0.32 (il Cd "grezzo"): velocita' massima reale ~22 km/h.
    const float DRAG_COEFF = 0.009f, ROLL_RESIST = 0.015f, WHEELBASE = 2.85f, MAX_STEER = 0.55f;
    // ---- Sterzo ----
    const float STEER_SPEED = 2.5f;     // da centro a fondo corsa in 0.4 s (tastiera -> sterzo progressivo)
    const float STEER_RETURN = 4f;      // il volante torna al centro piu' in fretta quando lo si lascia
    const float MAX_LAT_ACC = 14f;      // ~1.4 g: in velocita' l'angolo e' limitato dall'aderenza (v^2/R)
    const float GRIP = 10f, GRIP_HANDBRAKE = 1.2f; // quanto in fretta la direzione di marcia segue il muso
    const float STEERING_RATIO = 10f;   // gradi del volante per grado delle ruote
    // Asse del piantone (car-local, verso il cruscotto): PCA dei vertici del volante nel GLB
    static readonly Vector3 STEERING_AXIS = new Vector3(0f, -0.311f, 0.951f);

    Camera cam;
    Transform car;
    BmwWorld world;
    int paintIdx = 1;

    // ---- Stato auto ----
    Vector3 carPos = new Vector3(1.75f, 0f, 0f); // corsia di destra
    float carYaw, carSpeed;
    float velYaw;                  // direzione di marcia: diversa dal muso (carYaw) quando l'auto scivola
    float steerInput, steerAngle;  // volante -1..1 e angolo ruote (rad, + = sinistra)
    float wheelSpin, wheelRadius = 0.475f, wheelbase = WHEELBASE;

    // ---- Rig del modello: ruote e volante ----
    readonly List<Transform> frontWheels = new List<Transform>(), spinPivots = new List<Transform>();
    Transform steeringWheel;
    Vector3 eyeLocal = new Vector3(-0.53f, 1.53f, -0.25f); // occhi del pilota (guida a sinistra), car-local

    // ---- Camera ----
    CamMode camMode = CamMode.Follow, lastCamMode = CamMode.Orbital;
    float orbitalYaw = -0.4f, orbitalPitch = 0.22f, orbitalDist = 10f;
    float freeYaw, freePitch, freeFov = 45f;
    Vector3 freePos = new Vector3(0, 5, 20);
    float followDist = 9f, followHeight = 2.2f;
    float fpYaw, fpPitch; // sguardo in prima persona, relativo all'auto
    Vector3 followCamPos;
    bool followCamInitialized;

    // ---- Sole: parte a tramonto basso, cosi' all'avvio si vede il cielo caldo ----
    float sunElev = 0.06f, sunAzim = 1.85f;

    GUIStyle hudStyle, titleStyle, fpsStyle;
    float fps = 60f;

    void Start()
    {
        Debug.Log($"{Application.productName} v{Application.version}");
        if (carPrefab == null || pbrShader == null || skyShader == null)
        {
            Debug.LogError("BmwM4: assegna Car Prefab (bmw_m4.glb, richiede il pacchetto glTFast), Pbr Shader e Sky Shader nell'Inspector.", this);
            enabled = false; // niente Update/OnGUI con riferimenti mancanti
            return;
        }
        Application.targetFrameRate = 60;
        Cursor.lockState = CursorLockMode.Locked;

        cam = GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.farClipPlane = 1500f; // oltre la foschia (BmwPbr.shader)
        RenderSettings.skybox = new Material(skyShader);

        // ---- Auto: GLB sotto un pivot, centrato su X/Z e con le ruote a y=0 ----
        car = new GameObject("Car").transform;
        var model = Instantiate(carPrefab, car);
        var renderers = model.GetComponentsInChildren<Renderer>();
        Bounds box = renderers[0].bounds;
        foreach (var r in renderers) box.Encapsulate(r.bounds);
        model.transform.position -= new Vector3(box.center.x, box.min.y, box.center.z);
        SetupRig(model.transform);

        // Ogni materiale glTF -> materiale BMW/Pbr con i parametri di matdata (per nome)
        var cache = new Dictionary<string, Material>();
        foreach (var r in renderers)
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = PbrFor(mats[i], cache);
            r.sharedMaterials = mats;
        }

        world = new BmwWorld(pbrShader); // prato, strada, alberi, lampioni (BmwWorld.cs)
    }

    Material PbrFor(Material src, Dictionary<string, Material> cache)
    {
        if (src == null) return null;
        if (cache.TryGetValue(src.name, out var m)) return m;
        int gi = System.Array.FindIndex(GlbMaterials.All, x => x.name == src.name);
        if (gi < 0)
        {
            Debug.LogWarning($"Materiale non presente in GlbMaterials: {src.name}");
            return src;
        }
        var g = GlbMaterials.All[gi];
        // Texture albedo dal GLB: glTFast la chiama "baseColorTexture" (in URP gli shader clearcoat non hanno _MainTex)
        var albedo = src.HasTexture("baseColorTexture") ? src.GetTexture("baseColorTexture") : null;
        m = new Material(pbrShader) { name = g.name, mainTexture = albedo };
        m.SetVector("_BaseColor", new Vector4(g.baseR, g.baseG, g.baseB, g.baseA));
        m.SetFloat("_Metallic", g.metallic);
        m.SetFloat("_Roughness", g.roughness);
        m.SetFloat("_Clearcoat", g.clearcoat);
        m.SetFloat("_ClearcoatRough", g.clearcoatRough);
        m.SetVector("_Emissive", new Vector4(g.emR, g.emG, g.emB, 0f));
        m.SetFloat("_EmStrength", g.emStrength);
        m.SetFloat("_IsBody", g.IsBody && !g.blend ? 1f : 0f); // i vetri non prendono la vernice
        if (g.blend)
        {
            // Vetri: dopo gli opachi, senza depth write, trasparenti (alpha del GLB, premoltiplicata)
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.renderQueue = 3000;
        }
        return cache[src.name] = m;
    }

    // Ruote e volante: nel GLB ogni pezzo ha il pivot all'origine del modello, quindi creo dei pivot
    // al centro di ogni ruota (sterzo + rotolamento) e del volante, e ci sposto sotto i pezzi.
    // Nomi dei gruppi sotto "RootNode": tire*, Rim*, brake disc* girano; Brake* (pinze) sterzano soltanto.
    void SetupRig(Transform model)
    {
        Transform root = null;
        foreach (var t in model.GetComponentsInChildren<Transform>()) if (t.name == "RootNode") { root = t; break; }
        if (root == null) { Debug.LogWarning("BmwM4: RootNode non trovato, ruote e volante restano fermi"); return; }

        var spinParts = new List<Transform>[4];
        var calipers = new List<Transform>[4];
        var bounds = new Bounds[4];
        for (int q = 0; q < 4; q++) { spinParts[q] = new List<Transform>(); calipers[q] = new List<Transform>(); }
        Transform wheelGroup = null;

        foreach (Transform g in root)
        {
            string n = g.name.ToLowerInvariant();
            bool spin = n.StartsWith("tire") || n.StartsWith("rim") || n.StartsWith("brake disc");
            if (n == "steering wheel") { wheelGroup = g; continue; }
            if (!spin && !n.StartsWith("brake")) continue;
            var b = GroupBounds(g);
            int q = (b.center.x > 0f ? 1 : 0) + (b.center.z > 0f ? 2 : 0); // quadrante: destra/sinistra, avanti/dietro
            (spin ? spinParts : calipers)[q].Add(g);
            if (spin) { if (spinParts[q].Count == 1) bounds[q] = b; else bounds[q].Encapsulate(b); }
        }

        float front = 0f, rear = 0f, radius = 0f;
        for (int q = 0; q < 4; q++)
        {
            if (spinParts[q].Count == 0) { Debug.LogWarning("BmwM4: ruota non trovata, ruote ferme"); return; }
            var steer = new GameObject(q >= 2 ? "Wheel Front" : "Wheel Rear").transform;
            steer.SetParent(car, false);
            steer.localPosition = bounds[q].center; // l'auto e' ancora nell'origine: mondo = car-local
            var spin = new GameObject("Spin").transform;
            spin.SetParent(steer, false);
            foreach (var t in spinParts[q]) t.SetParent(spin, true);
            foreach (var t in calipers[q]) t.SetParent(steer, true);
            spinPivots.Add(spin);
            if (q >= 2) { frontWheels.Add(steer); front += bounds[q].center.z * 0.5f; }
            else rear += bounds[q].center.z * 0.5f;
            radius += bounds[q].extents.y * 0.25f;
        }
        wheelbase = front - rear;  // ~3.9 m: il modello e' piu' grande del vero
        wheelRadius = radius;

        if (wheelGroup != null)
        {
            var c = GroupBounds(wheelGroup).center;
            steeringWheel = new GameObject("Steering Wheel Pivot").transform;
            steeringWheel.SetParent(car, false);
            steeringWheel.localPosition = c;
            wheelGroup.SetParent(steeringWheel, true);
            eyeLocal = c + new Vector3(0f, 0.30f, -0.76f); // dietro e sopra il volante
        }
    }

    static Bounds GroupBounds(Transform g)
    {
        var rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(g.position, Vector3.zero);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    void Update()
    {
        // Spike dt: i primi frame possono durare secondi -> limite 1/30 s
        float dt = Mathf.Min(Time.deltaTime, 1f / 30f);
        var kb = Keyboard.current;
        var mouse = Mouse.current;

        // ===== INPUT =====
        if (kb.escapeKey.wasPressedThisFrame) Application.Quit();
        if (kb.tabKey.wasPressedThisFrame) camMode = (CamMode)(((int)camMode + 1) % 4);
        if (kb.vKey.wasPressedThisFrame) camMode = camMode == CamMode.Cockpit ? CamMode.Follow : CamMode.Cockpit;
        // Reset follow camera / sguardo SOLO quando si ENTRA nella modalita'
        if (camMode == CamMode.Follow && lastCamMode != CamMode.Follow) followCamInitialized = false;
        if (camMode == CamMode.Cockpit && lastCamMode != CamMode.Cockpit) fpYaw = fpPitch = 0f;
        lastCamMode = camMode;

        for (int k = 0; k < PAINT_OPTS.Length; k++)
            if (kb[Key.Digit1 + k].wasPressedThisFrame) paintIdx = k;

        bool accel = kb.wKey.isPressed || kb.upArrowKey.isPressed;
        bool brake = kb.sKey.isPressed || kb.downArrowKey.isPressed;
        bool turnLeft = kb.aKey.isPressed || kb.leftArrowKey.isPressed;
        bool turnRight = kb.dKey.isPressed || kb.rightArrowKey.isPressed;
        bool handbrake = kb.spaceKey.isPressed;

        // ===== FISICA =====
        // S = freno se in avanti, retromarcia se a fermo
        float engineForce = 0f;
        if (accel) engineForce = ACCEL * (carSpeed >= 0 ? 1f : 2f);
        if (brake)
        {
            if (carSpeed > 0.1f) engineForce = -BRAKE;
            else if (carSpeed < -0.1f) engineForce = BRAKE;
            else engineForce = -ACCEL * 0.6f;
        }

        float dragForce = -(DRAG_COEFF * carSpeed * Mathf.Abs(carSpeed) + ROLL_RESIST * carSpeed);
        if (handbrake && Mathf.Abs(carSpeed) > 0.5f) dragForce -= 15f * Mathf.Sign(carSpeed);

        carSpeed = Mathf.Clamp(carSpeed + (engineForce + dragForce) * dt, -MAX_SPEED * 0.4f, MAX_SPEED);

        // ===== STERZO =====
        // Il volante va verso il comando a velocita' limitata e torna al centro da solo
        float steerCmd = (turnLeft ? 1f : 0f) - (turnRight ? 1f : 0f);
        bool returning = steerCmd == 0f || steerCmd * steerInput < 0f;
        steerInput = Mathf.MoveTowards(steerInput, steerCmd, (returning ? STEER_RETURN : STEER_SPEED) * dt);
        // Aderenza: in velocita' l'angolo massimo e' quello che da' MAX_LAT_ACC (sottosterzo), da fermo MAX_STEER.
        // Col freno a mano si puo' sterzare di piu': il posteriore scivola (derapata).
        float steerLimit = Mathf.Min(MAX_STEER, Mathf.Atan(MAX_LAT_ACC * wheelbase / Mathf.Max(carSpeed * carSpeed, 0.01f)));
        if (handbrake) steerLimit = Mathf.Min(MAX_STEER, Mathf.Max(steerLimit * 2f, MAX_STEER * 0.5f));
        steerAngle = steerInput * steerLimit;

        // Bicycle model sul muso
        if (Mathf.Abs(carSpeed) > 0.01f)
            carYaw -= carSpeed * Mathf.Tan(steerAngle) / wheelbase * dt; // left-handed: sinistra = yaw negativo

        // La direzione di marcia insegue il muso: con poco grip (freno a mano) l'auto scivola di lato
        float slip = Mathf.DeltaAngle(velYaw * Mathf.Rad2Deg, carYaw * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        velYaw += slip * (1f - Mathf.Exp(-(handbrake ? GRIP_HANDBRAKE : GRIP) * dt));
        carSpeed -= carSpeed * Mathf.Abs(Mathf.Sin(slip)) * 1.5f * dt; // strisciare di lato frena

        var forward = new Vector3(Mathf.Sin(carYaw), 0f, Mathf.Cos(carYaw));
        carPos += new Vector3(Mathf.Sin(velYaw), 0f, Mathf.Cos(velYaw)) * carSpeed * dt;
        wheelSpin = Mathf.Repeat(wheelSpin + carSpeed * dt / wheelRadius, 2f * Mathf.PI);

        // ===== TRASFORMAZIONI (prima della camera: la prima persona segue l'auto di questo frame) =====
        car.SetPositionAndRotation(carPos, Quaternion.Euler(0f, carYaw * Mathf.Rad2Deg, 0f));
        var steerRot = Quaternion.Euler(0f, -steerAngle * Mathf.Rad2Deg, 0f); // +Y in Unity = destra
        foreach (var w in frontWheels) w.localRotation = steerRot;
        var spinRot = Quaternion.Euler(wheelSpin * Mathf.Rad2Deg, 0f, 0f);    // asse X = semiasse
        foreach (var w in spinPivots) w.localRotation = spinRot;
        if (steeringWheel != null)
            steeringWheel.localRotation = Quaternion.AngleAxis(steerAngle * Mathf.Rad2Deg * STEERING_RATIO, STEERING_AXIS);
        world.Follow(carPos);

        // ===== SOLE: ciclo lento (giorno -> tramonto), mai buio totale =====
        sunElev -= 0.0022f * dt;
        if (sunElev < -0.06f) sunElev = 0.50f;
        sunAzim += 0.008f * dt;
        var sunDir = new Vector3(-Mathf.Cos(sunElev) * Mathf.Cos(sunAzim), Mathf.Sin(sunElev), Mathf.Cos(sunElev) * Mathf.Sin(sunAzim));
        float warm = 1f - Mathf.Clamp01(sunElev / 0.30f);
        float dayF = Mathf.Clamp(sunElev * 4f + 0.45f, 0.25f, 1f);
        var sunCol = new Vector3(1f, 0.85f - 0.45f * warm, 0.60f - 0.50f * warm) * dayF;

        Shader.SetGlobalVector("_SunDir", sunDir);
        Shader.SetGlobalVector("_SunColor", sunCol);
        Shader.SetGlobalVector("_Paint", (Color)PAINT_OPTS[paintIdx]);

        // ===== CAMERA =====
        Vector2 m = mouse.delta.ReadValue(); // pixel, y verso l'alto (raylib: verso il basso)
        float wheel = mouse.scroll.ReadValue().y;
        if (camMode != CamMode.Free) freeFov = 45f;
        Vector3 target = carPos + Vector3.up * 0.8f;
        Vector3 camPos, camTarget = target;

        switch (camMode)
        {
            case CamMode.Orbital:
                orbitalYaw += m.x * 0.003f;
                orbitalPitch = Mathf.Clamp(orbitalPitch - m.y * 0.003f, -0.1f, 1.2f);
                orbitalDist = Mathf.Clamp(orbitalDist - wheel * 0.8f, 4f, 40f);
                camPos = target + orbitalDist * new Vector3(
                    Mathf.Cos(orbitalPitch) * Mathf.Sin(orbitalYaw),
                    Mathf.Sin(orbitalPitch),
                    Mathf.Cos(orbitalPitch) * Mathf.Cos(orbitalYaw));
                break;

            case CamMode.Follow:
                var desiredPos = target - forward * followDist + Vector3.up * followHeight;
                if (!followCamInitialized)
                {
                    followCamPos = desiredPos;
                    followCamInitialized = true;
                }
                followCamPos = Vector3.Lerp(followCamPos, desiredPos, 1f - Mathf.Pow(0.94f, 60f * dt));
                camPos = followCamPos;
                followDist = Mathf.Clamp(followDist - wheel * 0.5f, 5f, 25f);
                break;

            case CamMode.Cockpit:
                // Sguardo libero col mouse (relativo all'auto), un po' dentro la curva
                fpYaw = Mathf.Clamp(fpYaw + m.x * 0.003f, -1.8f, 1.8f);
                fpPitch = Mathf.Clamp(fpPitch + m.y * 0.003f, -0.6f, 0.5f);
                camPos = car.TransformPoint(eyeLocal);
                camTarget = camPos + car.rotation * Quaternion.Euler(-fpPitch * Mathf.Rad2Deg, (fpYaw - steerAngle * 0.3f) * Mathf.Rad2Deg, 0f) * Vector3.forward;
                break;

            default: // CamMode.Free
                freeYaw += m.x * 0.003f;
                freePitch = Mathf.Clamp(freePitch - m.y * 0.003f, -1.5f, 1.5f);
                float moveSpeed = 20f * dt * (kb.leftShiftKey.isPressed ? 4f : 1f);
                var fwd = new Vector3(Mathf.Cos(freePitch) * Mathf.Sin(freeYaw), Mathf.Sin(freePitch), Mathf.Cos(freePitch) * Mathf.Cos(freeYaw));
                var rgt = new Vector3(Mathf.Cos(freeYaw), 0f, -Mathf.Sin(freeYaw));
                if (kb.wKey.isPressed) freePos += fwd * moveSpeed;
                if (kb.sKey.isPressed) freePos -= fwd * moveSpeed;
                if (kb.dKey.isPressed) freePos += rgt * moveSpeed;
                if (kb.aKey.isPressed) freePos -= rgt * moveSpeed;
                if (kb.qKey.isPressed) freePos.y += moveSpeed;
                if (kb.eKey.isPressed) freePos.y -= moveSpeed;
                camPos = freePos;
                camTarget = freePos + fwd;
                freeFov = Mathf.Clamp(freeFov - wheel * 2f, 20f, 90f);
                break;
        }

        cam.fieldOfView = camMode == CamMode.Cockpit ? 70f : freeFov;
        transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(camTarget - camPos));


        fps = Mathf.Lerp(fps, 1f / Mathf.Max(Time.unscaledDeltaTime, 1e-4f), 0.05f);
    }

    // ---- HUD (testo nero su sfondo chiaro semi-trasparente) ----
    void OnGUI()
    {
        if (hudStyle == null)
        {
            hudStyle = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            hudStyle.normal.textColor = Color.black;
            titleStyle = new GUIStyle(hudStyle) { fontSize = 20 };
            fpsStyle = new GUIStyle(GUI.skin.label) { fontSize = 20 };
            fpsStyle.normal.textColor = new Color(0f, 0.62f, 0.18f);
        }

        GUI.color = new Color(1f, 1f, 1f, 200f / 255f);
        GUI.DrawTexture(new Rect(5, 5, 480, 110), Texture2D.whiteTexture);
        GUI.color = Color.white;

        const float x = 10, w = 800, h = 24, lineH = 22;
        float y = 10;
        GUI.Label(new Rect(x, y, w, h), "BMW M4 2021 - PBR Tramonto + Strada", titleStyle); y += lineH;
        GUI.Label(new Rect(x, y, w, h), $"Camera: {MODE_STR[(int)camMode]}  [TAB]  [V] prima persona", hudStyle); y += lineH;
        GUI.Label(new Rect(x, y, w, h), "W/S accel/brake  A/D sterza  SPAZIO freno a mano  1-5: vernice", hudStyle); y += lineH;
        GUI.Label(new Rect(x, y, w, h), $"Vel: {Mathf.Abs(carSpeed) * 3.6f:F0} km/h  Sterzo: {steerAngle * Mathf.Rad2Deg:F0} deg  Pos: {carPos.x:F0}, {carPos.z:F0}", hudStyle); y += lineH;
        GUI.Label(new Rect(x, y, w, h), $"Vernice: {paintIdx + 1}  Sole: {sunElev * Mathf.Rad2Deg:F1} deg", hudStyle);
        GUI.Label(new Rect(Screen.width - 90, 10, 90, h), $"{fps:F0} FPS", fpsStyle);
    }
}
