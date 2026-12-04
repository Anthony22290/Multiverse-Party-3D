using System.Linq;
using UnityEngine;

/// <summary>
/// FÚTBOL LOCO (equipos, 2026-11-25) · Un balón enorme en un campo con paredes. Toca el balón para llevarlo y usa el
/// acelerón (Shift / clic) para chutar fuerte. ROJO ataca hacia la derecha, AZUL hacia la izquierda. 3 minutos.
/// </summary>
public sealed class FutbolLoco : TeamGame
{
    protected override int MusicTrack => 0;
    public override string Title => "FÚTBOL LOCO";
    public override string Rules => "Un balón gigante y dos porterías. Empuja el balón tocándolo y usa el acelerón para chutar fuerte.\nEl ROJO ataca hacia la derecha y el AZUL hacia la izquierda.\nGana el equipo con más goles en 3 minutos.";
    public override string Controls => "WASD moverte · Espacio saltar · Shift o clic: acelerón (chute fuerte)";
    public override Color Accent => new Color(.5f, 1f, .55f);
    protected override float CameraDistance => 30f;
    protected override Vector3 CameraFocus => Vector3.Lerp(Vector3.zero, ball != null ? ball.position : Vector3.zero, .45f);

    public const float HalfX = 16f, HalfZ = 10f, GoalHalf = 3.2f, BallR = .75f;
    int lastTouch = -1; float stuck;
    Rigidbody ballBody; Transform ball; float kickoffAt = -1f; readonly float[] nextTouch = new float[8];
    public Vector3 BallPos => ball.position;
    public Vector3 BallVel => ballBody.linearVelocity;
    public static Vector3 GoalOf(int team) => new Vector3(team == 0 ? -HalfX : HalfX, 0, 0);   // the goal a team defends
    public static Vector3 TargetGoal(int team) => GoalOf(1 - team);

    protected override void SetupMover(PartyMover p) { p.Speed = 6.6f; p.DashSpeed = 14f; p.DashCooldown = 1.6f; }
    protected override Vector3 SpawnPoint(int team, int i, int size)
    {
        float x = (team == 0 ? -1 : 1) * (i == 0 ? HalfX - 2.5f : 6f + (i % 2) * 3f);
        float z = i == 0 ? 0 : ((i - 1) - (size - 2) * .5f) * 3.2f;
        return new Vector3(x, .3f, z);
    }
    protected override void AddBot(PartyMover p) => p.gameObject.AddComponent<FutbolBot>().Init(this, p);

    protected override void BuildWorld()
    {
        var root = new GameObject("Campo").transform;
        EscapeKit.Block(root, "Césped", new Vector3(0, -.5f, 0), new Vector3(HalfX * 2f + 8f, 1f, HalfZ * 2f + 8f), Mat(new Color(.4f, .72f, .35f), .05f), .05f, true);
        for (int k = 0; k < 8; k++)
            EscapeKit.Block(root, "Franja", new Vector3(-HalfX + (k + .5f) * HalfX / 4f, .005f, 0), new Vector3(HalfX / 4f, .01f, HalfZ * 2f), Mat(k % 2 == 0 ? new Color(.45f, .78f, .38f) : new Color(.4f, .72f, .34f), .05f), .005f, false);
        var white = Mat(Color.white, .2f);
        EscapeKit.Block(root, "Línea central", new Vector3(0, .02f, 0), new Vector3(.18f, .02f, HalfZ * 2f), white, .005f, false);
        for (int k = 0; k < 36; k++) { float a = k * 10f; var s = EscapeKit.Block(root, "Círculo", Quaternion.Euler(0, a, 0) * Vector3.forward * 3f + Vector3.up * .02f, new Vector3(.55f, .02f, .15f), white, .005f, false); s.transform.rotation = Quaternion.Euler(0, a + 90f, 0); }
        // Walls with gaps for the goals.
        var wall = Mat(new Color(.95f, .95f, 1f), .3f);
        EscapeKit.Block(root, "Banda", new Vector3(0, .8f, HalfZ + .4f), new Vector3(HalfX * 2f + 1.6f, 1.6f, .8f), wall, .1f, true);
        EscapeKit.Block(root, "Banda", new Vector3(0, .8f, -HalfZ - .4f), new Vector3(HalfX * 2f + 1.6f, 1.6f, .8f), wall, .1f, true);
        for (int s = -1; s <= 1; s += 2)
        {
            float len = HalfZ - GoalHalf;
            EscapeKit.Block(root, "Fondo", new Vector3(s * (HalfX + .4f), .8f, GoalHalf + len * .5f), new Vector3(.8f, 1.6f, len), wall, .1f, true);
            EscapeKit.Block(root, "Fondo", new Vector3(s * (HalfX + .4f), .8f, -GoalHalf - len * .5f), new Vector3(.8f, 1.6f, len), wall, .1f, true);
            // The goal: a box open towards the pitch.
            var gc = TeamColors[s < 0 ? 0 : 1];
            var net = Mat(Color.Lerp(gc, Color.white, .5f), .2f);
            EscapeKit.Block(root, "Red", new Vector3(s * (HalfX + 2.6f), 1.4f, 0), new Vector3(.3f, 2.8f, GoalHalf * 2f + .6f), net, .05f, true);
            EscapeKit.Block(root, "Lateral portería", new Vector3(s * (HalfX + 1.4f), 1.4f, GoalHalf + .3f), new Vector3(2.4f, 2.8f, .3f), net, .05f, true);
            EscapeKit.Block(root, "Lateral portería", new Vector3(s * (HalfX + 1.4f), 1.4f, -GoalHalf - .3f), new Vector3(2.4f, 2.8f, .3f), net, .05f, true);
            EscapeKit.Block(root, "Larguero", new Vector3(s * (HalfX + .2f), 2.9f, 0), new Vector3(.3f, .3f, GoalHalf * 2f + .9f), EscapeKit.Glow(gc, 1.2f), .05f, false);
            EscapeKit.Block(root, "Techo portería", new Vector3(s * (HalfX + 1.4f), 2.85f, 0), new Vector3(2.4f, .2f, GoalHalf * 2f + .6f), net, .03f, true);
            EscapeKit.Block(root, "Área", new Vector3(s * (HalfX - 2f), .015f, 0), new Vector3(4f, .02f, GoalHalf * 2f + 2f), Mat(Color.Lerp(gc, new Color(.45f, .78f, .38f), .6f), .05f), .005f, false);
        }
        // Stands with a crowd of little blocks.
        var rnd = new System.Random(3);
        for (int s = -1; s <= 1; s += 2)
            for (int row = 0; row < 3; row++)
            {
                EscapeKit.Block(root, "Grada", new Vector3(0, .6f + row * .9f, s * (HalfZ + 2.5f + row * 1.3f)), new Vector3(HalfX * 2f + 4f, .5f, 1.2f), Mat(new Color(.6f, .62f, .75f), .2f), .05f, false);
                for (int k = 0; k < 22; k++)
                    EscapeKit.Block(root, "Espectador", new Vector3(-HalfX - 1f + k * 1.6f + (float)rnd.NextDouble() * .4f, 1.25f + row * .9f, s * (HalfZ + 2.5f + row * 1.3f)), new Vector3(.5f, .8f, .5f), Mat(Color.HSVToRGB((float)rnd.NextDouble(), .55f, 1f), .2f), .1f, false);
            }
        // The ball.
        var b = GameObject.CreatePrimitive(PrimitiveType.Sphere); b.name = "Balón"; b.transform.localScale = Vector3.one * BallR * 2f;
        b.GetComponent<Renderer>().sharedMaterial = Mat(new Color(1f, .97f, .9f), .5f);
        for (int k = 0; k < 6; k++) EscapeKit.Shape(PrimitiveType.Sphere, b.transform, "Parche", Quaternion.Euler(k * 60f, k * 47f, 0) * Vector3.forward * .42f, Vector3.one * .3f, Mat(new Color(.15f, .15f, .2f), .3f), false);
        ballBody = b.AddComponent<Rigidbody>(); ballBody.mass = .6f; ballBody.linearDamping = .45f; ballBody.angularDamping = .6f; ballBody.interpolation = RigidbodyInterpolation.Interpolate; ballBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var pm = new PhysicsMaterial("Balón") { bounciness = .55f, bounceCombine = PhysicsMaterialCombine.Maximum, dynamicFriction = .3f, staticFriction = .3f };
        b.GetComponent<Collider>().sharedMaterial = pm;
        ball = b.transform; ResetBall();
        Sun(); EscapeKit.PointLight(root, new Vector3(0, 10f, 0), new Color(1f, .95f, .85f), 30f, 1.2f);
        Camera.main.backgroundColor = new Color(.55f, .8f, 1f);
    }

    void ResetBall() { ballBody.linearVelocity = Vector3.zero; ballBody.angularVelocity = Vector3.zero; ball.position = new Vector3(0, 1.5f, 0); }

    protected override void Tick(float dt)
    {
        if (kickoffAt > 0f)
        {
            if (Time.time < kickoffAt) return;
            kickoffAt = -1f; ResetBall();
            int[] idx = new int[2]; int[] size = { Of(0).Count(), Of(1).Count() };
            foreach (var p in Players) { int t = TeamOf(p); p.Teleport(SpawnPoint(t, idx[t]++, size[t])); }
            Big("¡SAQUE!", Accent, 1f); Play("whistle", .6f);
        }
        // Touches and kicks.
        foreach (var p in Players)
        {
            Vector3 d = ball.position - p.transform.position; d.y = 0; float dist = d.magnitude;
            if (dist > BallR + .75f || Time.time < nextTouch[p.Slot] || ball.position.y > 2.4f) continue;
            nextTouch[p.Slot] = Time.time + .12f; lastTouch = p.Slot;
            Vector3 dir = d.normalized;
            if (p.Dashing) { PlayFor(p, "kick", .9f); var f = p.transform.forward; f.y = 0; dir = (f.normalized * .7f + dir * .3f).normalized; ballBody.linearVelocity = dir * 17f + Vector3.up * 3.5f; nextTouch[p.Slot] = Time.time + .35f; trauma = Mathf.Max(trauma, p.IsHuman ? .25f : 0f); }
            else { var v = ballBody.linearVelocity; float along = Vector3.Dot(v, dir); if (along < 6.5f) ballBody.linearVelocity = v + dir * (6.5f - along) * .8f + Vector3.up * .4f; }
        }
        DashHits(1.2f, 8f, .6f);
        // Goals.
        var bp = ball.position;
        if (Mathf.Abs(bp.x) > HalfX + .6f && Mathf.Abs(bp.z) < GoalHalf + .2f && bp.y < 2.9f)
        {
            int scorer = bp.x > 0 ? 0 : 1;
            Score[scorer]++; Play("goal", .9f); if (lastTouch >= 0 && Team[lastTouch] == scorer) Credit(Players[lastTouch], 1f);
            MultiverseFX.Rainbow(bp + Vector3.up, 40, 9); trauma = .5f;
            Big("¡GOOOL DEL " + TeamNames[scorer] + "!", TeamColors[scorer], 2f);
            FeedLine("gol del " + TeamNames[scorer] + " (" + Score[0] + " - " + Score[1] + ")");
            ballBody.linearVelocity *= .2f; kickoffAt = Time.time + 2.2f;
        }
        if (bp.y < -5f || Mathf.Abs(bp.x) > HalfX + 6f || Mathf.Abs(bp.z) > HalfZ + 4f) ResetBall();
        // 2026-11-29 · el balón se podía quedar quieto encima del techo de una portería o sobre una banda: si está
        // parado fuera del césped (alto o detrás de las líneas) más de 1 s, sale rodando hacia el centro.
        bool offPitch = bp.y > 2.2f || Mathf.Abs(bp.x) > HalfX + .2f && bp.y > 1.2f || Mathf.Abs(bp.z) > HalfZ - .1f && bp.y > 1.2f;
        stuck = offPitch && ballBody.linearVelocity.magnitude < 2.5f ? stuck + dt : 0f;
        if (stuck > 1f)
        {
            stuck = 0f;
            Vector3 to = new Vector3(-bp.x, 0, -bp.z).normalized;
            ballBody.linearVelocity = to * 7f + Vector3.up * 5f;
            MultiverseFX.Burst(bp, Color.white, 10, 4); Play("bump", .5f);
        }
    }

    protected override void HudExtra()
    {
        if (Human == null) return;
        PartyHud.Label(new Rect(0, PartyHud.H - 40, PartyHud.W, 26), Team[0] == 0 ? "atacas hacia la DERECHA →" : "← atacas hacia la IZQUIERDA", PartyHud.Small, TeamColors[Team[0]]);
    }
}

/// <summary>Bot de fútbol: el más cercano de cada equipo va a por el balón y chuta hacia la portería rival; el resto se coloca.</summary>
public sealed class FutbolBot : MonoBehaviour
{
    FutbolLoco g; PartyMover me; float skill, think; Vector3 goal;
    public void Init(FutbolLoco game, PartyMover mover) { g = game; me = mover; skill = MultiverseSettings.BotSkill(.35f + Random.value * .6f); }

    void Update()
    {
        if (g == null || !g.CanMove) { if (me != null) me.InMove = Vector3.zero; return; }
        int team = g.TeamOf(me);
        Vector3 ball = g.BallPos + g.BallVel * .25f; ball.y = 0;
        if (Time.time >= think)
        {
            think = Time.time + Mathf.Lerp(.3f, .1f, skill);
            var mates = g.Of(team).OrderBy(p => TeamBot.Flat(p.transform.position, ball)).ToList();
            int rank = mates.IndexOf(me);
            Vector3 target = FutbolLoco.TargetGoal(team), own = FutbolLoco.GoalOf(team);
            if (rank == 0 || (rank == 1 && TeamBot.Flat(me.transform.position, ball) < 4f))
            {
                // Get behind the ball (relative to the rival goal), then push through it.
                Vector3 toGoal = (target - ball).normalized;
                Vector3 behind = ball - toGoal * 1.4f;
                goal = TeamBot.Flat(me.transform.position, behind) > 1.2f && Vector3.Dot(me.transform.position - ball, toGoal) > -.3f ? behind + Vector3.Cross(Vector3.up, toGoal) * (me.transform.position.z > ball.z ? 1.2f : -1.2f) : ball + toGoal;
                Vector3 me2b = ball - me.transform.position; me2b.y = 0;
                if (me2b.magnitude < 2.2f && Vector3.Dot(me2b.normalized, toGoal) > .75f && me.DashReady >= 1f && Random.value < skill + .2f) me.InDash = true;
            }
            else if (rank == mates.Count - 1) goal = Vector3.Lerp(own, ball, .25f);   // keeper-ish
            else
            {
                float side = (rank % 2 == 0 ? 1 : -1) * 4f;
                goal = Vector3.Lerp(own, ball, .55f + rank * .05f) + new Vector3(0, 0, side);
            }
            goal.x = Mathf.Clamp(goal.x, -FutbolLoco.HalfX + .6f, FutbolLoco.HalfX - .6f); goal.z = Mathf.Clamp(goal.z, -FutbolLoco.HalfZ + .6f, FutbolLoco.HalfZ - .6f);
        }
        TeamBot.Go(me, goal, .5f);
    }
}
