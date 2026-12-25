using UnityEngine;
using CrcMove.Controller;
using HarmonyLib;

public static class RideCheck
{
    private const string Id = "FieldJump.RideCheck";
    private static KeyCode press, throttle, turn;
    private static bool defaultRun;
    public static string Result = "";

    public static void Down(KeyCode __0, ref bool __result)
    {
        if (__0 == press && press != KeyCode.None)
        {
            __result = true;
            press = KeyCode.None;
        }
    }

    public static void Hold(KeyCode __0, ref bool __result)
    {
        if (__0 != KeyCode.None && (__0 == throttle || __0 == turn))
            __result = true;
    }

    private static void Check(bool ok, string action)
    {
        Result += (ok ? "成功 " : "失敗 ") + action + "\n";
    }

    private static AudioSource Sound(PlayerMoveController player, string clip)
    {
        var sources = player.transform.Find("Scooter").GetComponents<AudioSource>();
        return System.Array.Find(sources, s => s.clip.name == clip);
    }

    private static bool RidingBehind(PlayerMoveController player, ChaserMoveController follower)
    {
        var local = player.transform.InverseTransformPoint(follower.transform.position);
        return Mathf.Abs(local.x) < 0.05f && Mathf.Abs(local.y) < 0.05f &&
            local.z < -0.35f && local.z > -0.8f && Vector3.Angle(player.transform.forward, follower.transform.forward) < 2f;
    }

    private static System.Collections.IEnumerator CheckJump(PlayerMoveController player, int presses,
        int expected, string action, ChaserMoveController follower = null)
    {
        var start = player.transform.position;
        bool riding = player.transform.Find("Scooter") != null;
        var jump = riding ? Sound(player, "Jump") : null;
        var airJump = riding ? Sound(player, "AirJump") : null;
        bool groundPlaying = false, airPlaying = false;
        string sounds = "";
        int peaks = 0;
        float previous = 0f;
        bool rising = false;
        press = KeyCode.Space;
        for (int i = 0; i < 240; i++)
        {
            yield return null;
            float height = player.transform.position.y - start.y;
            if (riding)
            {
                if (jump.isPlaying && !groundPlaying)
                    sounds += "地上";
                if (airJump.isPlaying && !airPlaying)
                    sounds += "空中";
                groundPlaying = jump.isPlaying;
                airPlaying = airJump.isPlaying;
            }
            if (height > 0.5f && height > previous)
                rising = true;
            if (rising && height < previous)
            {
                peaks++;
                if (follower != null)
                    Check(RidingBehind(player, follower), peaks + "段目の頂点で二人乗りを維持");
                rising = false;
                if (peaks < presses)
                    press = KeyCode.Space;
            }
            previous = height;
            if (peaks > 0 && height < 0.02f)
                break;
        }
        for (int i = 0; i < 20; i++) yield return null;
        Check(peaks == expected && Vector3.Distance(player.transform.position, start) < 0.1f,
            action + "（" + peaks + "段）");
        if (riding)
            Check(sounds == (expected == 1 ? "地上" : "地上空中"), action + "の発音順 " + sounds);
    }

    private static System.Collections.IEnumerator CheckRideMotion(PlayerMoveController p, ChaserMoveController follower,
        BoxCollider ramp, WaitForEndOfFrame wait)
    {
        Transform head = null, tip = null;
        float length = 0.1f;
        foreach (var hair in follower.maid.body0.GetComponentsInChildren<DynamicYureBone>())
        {
            if (!hair.isActiveAndEnabled || !hair.IsMagicaCloth2Mode ||
                (hair.mpn != MPN.hairt && hair.mpn != MPN.hairr && hair.mpn != MPN.hairs))
                continue;
            var cloth = hair.MagicaCloth2Controller?.Cloth;
            if (cloth == null || !cloth.isActiveAndEnabled)
                continue;
            foreach (var root in cloth.SerializeData.rootBones)
            {
                var end = root;
                while (end.childCount > 0)
                    end = end.GetChild(0);
                float span = Vector3.Distance(root.position, end.position);
                if (span <= length)
                    continue;
                length = span;
                head = root.parent;
                tip = end;
            }
        }
        var flat = new GameObject("Runup") { layer = ramp.gameObject.layer };
        flat.transform.SetParent(ramp.transform);
        flat.transform.position = ramp.transform.TransformPoint(Vector3.back * ramp.size.z * 0.5f);
        var floor = flat.AddComponent<BoxCollider>();
        floor.center = new Vector3(0f, -0.5f, -4f);
        floor.size = new Vector3(8f, 1f, 8f);
        var from = flat.transform.position + Vector3.back * 5f + Vector3.up * 0.05f;
        p.StopMovementImmediately();
        p.SetPos(from);
        follower.SetPos(from + Vector3.left);
        p.Camera.aroundAngle = new Vector2(0f, 12f);
        yield return wait;
        press = KeyCode.B;
        for (int i = 0; i < 20; i++) yield return wait;
        press = KeyCode.Q;
        for (int i = 0; i < 10; i++) yield return wait;
        Check(RidingBehind(p, follower), "坂の手前で二人乗り");
        throttle = KeyCode.W;
        for (int i = 0; i < 60; i++) yield return wait;
        var board = p.transform.Find("Scooter");
        var driver = p.maid.body0.m_trBones.Find("Bip01");
        var passenger = follower.maid.body0.m_trBones.Find("Bip01");
        var front = new Bounds(board.InverseTransformPoint(driver.position), Vector3.zero);
        var rear = new Bounds(board.InverseTransformPoint(passenger.position), Vector3.zero);
        var range = new Bounds();
        for (int i = 1; i <= 60; i++)
        {
            yield return wait;
            front.Encapsulate(board.InverseTransformPoint(driver.position));
            rear.Encapsulate(board.InverseTransformPoint(passenger.position));
            if (tip != null && i == 30)
                range.center = head.InverseTransformPoint(tip.position);
            if (tip != null && i > 30)
                range.Encapsulate(head.InverseTransformPoint(tip.position));
        }
        throttle = KeyCode.None;
        UnityEngine.Object.Destroy(flat);
        Check(front.size.y > 0.002f && front.size.y < 0.03f && rear.size.y > 0.002f && rear.size.y < 0.03f,
            "定速走行中も二人が軽く膝を曲げ伸ばしする");
        if (tip == null)
        {
            Result += "対象外 計測できる長さの髪なし\n";
            yield break;
        }
        float mm = range.size.magnitude * 1000f;
        Check(p.transform.position.y > from.y + 2f && mm > 2f,
            "二人乗りで坂を定速走行中も毛先が揺れる " + mm.ToString("F1") + " mm");
    }

    private static System.Collections.IEnumerator CheckDrift(PlayerMoveController p, ChaserMoveController follower,
        BoxCollider track, WaitForEndOfFrame wait)
    {
        track.size = new Vector3(400f, 1f, 400f);
        var start = track.transform.position + Vector3.back * 150f;
        p.StopMovementImmediately();
        p.SetPos(start + Vector3.up * 0.05f);
        if (follower != null)
            follower.SetPos(start + Vector3.left);
        p.Camera.aroundAngle = new Vector2(0f, 12f);
        yield return wait;
        press = KeyCode.B;
        yield return wait;
        if (follower != null)
            press = KeyCode.Q;
        yield return wait;
        throttle = KeyCode.W;
        GameMain.ConfigManager.game.DefaultMoveRun = true;
        for (int i = 0; i < 350; i++) yield return wait;
        float from = p.transform.position.z;
        for (int i = 0; i < 30; i++) yield return wait;
        float speedKmh = (p.transform.position.z - from) * 2f * 3.6f;
        Check(Mathf.Abs(speedKmh - 144f) < 0.36f, "レース外の最高速度 " + speedKmh + " km/h");
        var skid = Sound(p, "Skid");
        var scrape = Sound(p, "Scrape");
        var skidStart = Sound(p, "SkidStart");
        var grip = Sound(p, "Grip");
        Check(!skid.isPlaying && !scrape.isPlaying && !skidStart.isPlaying && !grip.isPlaying,
            "高速直進中はドリフト音なし");

        press = KeyCode.Space;
        for (int i = 0; i < 20 && p.transform.position.y < start.y + 0.1f; i++) yield return wait;
        var takeoff = p.transform.position;
        Check(Sound(p, "Jump").isPlaying, "踏み切りでジャンプ音");
        throttle = KeyCode.D;
        for (int i = 0; i < 12; i++) yield return wait;
        var flight = p.transform.position - takeoff;
        Check(Sound(p, "Motor").isPlaying && !Sound(p, "Tire").isPlaying && !skid.isPlaying &&
            !scrape.isPlaying && !skidStart.isPlaying && !grip.isPlaying,
            "空中で旋回してもモーター音が続き、転がり音とドリフト音は止まる");
        Check(p.transform.position.y > start.y + 0.1f && p.transform.forward.x > 0.4f &&
            Mathf.Abs(flight.x) < 0.1f && flight.z > 7.8f, "空中で車体だけ右に向き、飛び出した方向と速度を保つ");
        for (int i = 0; i < 100 && p.transform.position.y > start.y + 0.02f; i++) yield return wait;
        var landing = p.transform.position;
        yield return wait;
        Check(Sound(p, "Landing").isPlaying, "接地で着地音");
        Check(skidStart.isPlaying && !grip.isPlaying, "着地から滑り始める瞬間にタイヤが鳴る");
        for (int i = 1; i < 10; i++) yield return wait;
        var slide = p.transform.position - landing;
        Check(skid.isPlaying && scrape.isPlaying, "深い横滑りで摩擦音ときしみが重なる");
        Check(Mathf.Abs(landing.y - start.y) < 0.03f && p.transform.forward.x > 0.9f &&
            slide.z > 3f && slide.x > 0.2f, "着地直後は横滑りしながら右へ曲がる");
        if (follower != null)
            Check(RidingBehind(p, follower), "ドリフト中も二人乗りを維持");
        int recoveries = 0;
        bool gripping = false;
        for (int i = 0; i < 50; i++)
        {
            yield return wait;
            if (grip.isPlaying && !gripping)
                recoveries++;
            gripping = grip.isPlaying;
        }
        Check(recoveries == 1, "グリップを取り戻すときに一度だけタイヤが鳴る");
        var straight = p.transform.position;
        for (int i = 0; i < 10; i++) yield return wait;
        var travel = p.transform.position - straight;
        Check(travel.x > 4.8f && Mathf.Abs(travel.z) < 0.1f, "ドリフト後は車体の向きに直進");
        Check(!skid.isPlaying && !scrape.isPlaying && !skidStart.isPlaying && !grip.isPlaying,
            "直進に戻るとドリフト音が止まる");
        throttle = KeyCode.W;
        for (int i = 0; i < 30; i++) yield return wait;
        var corner = p.transform.position;
        Check(p.transform.forward.z > 0.99f, "レース外は最高速でも前進入力だけで0.5秒で90度旋回");
        Check(skid.isPlaying, "レース外の最高速で急旋回するとドリフト音");
        for (int i = 0; i < 5; i++) yield return wait;
        Check(p.transform.forward.z > 0.99f && p.transform.position.x > corner.x + 0.8f &&
            p.transform.position.z > corner.z + 1f, "高速走行中の急旋回で横滑り");
        throttle = turn = KeyCode.None;
    }

    private static System.Collections.IEnumerator StartDash(PlayerMoveController p, ChaserMoveController follower,
        Vector3 start, float angle, WaitForEndOfFrame wait)
    {
        p.StopMovementImmediately();
        p.SetPos(start + Vector3.up * 0.05f);
        if (follower != null)
            follower.SetPos(start + Vector3.left * 2f);
        p.Camera.aroundAngle = new Vector2(angle, 12f);
        yield return wait;
        press = KeyCode.B;
        yield return wait;
        yield return wait;
        throttle = KeyCode.W;
        GameMain.ConfigManager.game.DefaultMoveRun = true;
    }

    private static System.Collections.IEnumerator CheckWall(PlayerMoveController p, ChaserMoveController follower,
        GameObject surface, WaitForEndOfFrame wait)
    {
        var wall = surface.AddComponent<BoxCollider>();
        wall.size = new Vector3(24f, 5f, 1f);
        wall.center = new Vector3(0f, 2.5f, 0.5f);
        var center = surface.transform.position;
        var start = center + Vector3.back * 12f;
        foreach (float angle in new[] { 30f, 0f })
        {
            yield return StartDash(p, follower, start, angle, wait);
            for (int i = 0; i < 150 && p.transform.position.z < center.z - 0.35f; i++) yield return wait;
            var contact = p.transform.position;
            Check(contact.z > center.z - 0.4f && contact.z < center.z, "壁の手前で接触 " + angle + "度");
            if (angle != 0f)
            {
                throttle = turn = KeyCode.None;
                for (int i = 0; i < 12; i++) yield return wait;
                var slide = p.transform.position - contact;
                Check(slide.x > 1.3f && slide.x < 2.2f && Mathf.Abs(slide.z) < 0.05f,
                    "斜めに当たると壁沿いの勢いを保つ");
                var midway = p.transform.position;
                for (int i = 0; i < 12; i++) yield return wait;
                float next = p.transform.position.x - midway.x;
                Check(next > 1f && next < slide.x && p.transform.forward.x > 0.98f,
                    "アクセルを離すと壁沿いに減速して車体が壁と平行になる");
                for (int i = 0; i < 45; i++) yield return wait;
                Check(p.transform.position.x > center.x + 13f && Mathf.Abs(p.transform.position.z - contact.z) < 0.1f,
                    "壁の端を抜けても壁沿いの慣性で進む");
            }
            else
            {
                float rebound = 0f;
                for (int i = 0; i < 36; i++)
                {
                    yield return wait;
                    rebound = Mathf.Max(rebound, contact.z - p.transform.position.z);
                }
                Check(rebound > 0.4f && rebound < 1f, "Wを押し続けても正面衝突で跳ね返る " + rebound + "m");
                for (int i = 0; i < 30; i++) yield return wait;
                var stopped = p.transform.position;
                for (int i = 0; i < 20; i++) yield return wait;
                Check(Vector3.Distance(stopped, contact) < 0.03f &&
                    Vector3.Distance(p.transform.position, stopped) < 0.005f, "壁を押し続けても跳ね続けない");
                p.Camera.aroundAngle = new Vector2(45f, 12f);
                for (int i = 0; i < 60; i++) yield return wait;
                var restart = p.transform.position - stopped;
                Check(restart.x > 3f && Mathf.Abs(restart.z) < 0.05f, "停止後も壁に接したまま斜め前に入力すると壁沿いに発進できる");
            }
            throttle = turn = KeyCode.None;
        }
        wall.size = new Vector3(80f, 5f, 1f);
        start = center + Vector3.back * 67f;
        yield return StartDash(p, follower, start, 15f, wait);
        for (int i = 0; i < 250 && p.transform.position.z < center.z - 6f; i++) yield return wait;
        throttle = KeyCode.D;
        p.Camera.aroundAngle = new Vector2(0f, 12f);
        for (int i = 0; i < 30 && p.transform.position.z < center.z - 0.35f; i++) yield return wait;
        var corner = p.transform.position;
        p.Camera.aroundAngle = new Vector2(45f, 12f);
        for (int i = 0; i < 10; i++) yield return wait;
        Check(corner.z > center.z - 0.4f && p.transform.position.z < corner.z - 0.3f &&
            p.transform.position.x > corner.x + 2f, "地上のドリフトで接触直後に壁から離れられる");
        throttle = turn = KeyCode.None;

        yield return StartDash(p, follower, start, 0f, wait);
        for (int i = 0; i < 250 && p.transform.position.z < center.z - 19f; i++) yield return wait;
        press = KeyCode.Space;
        for (int i = 0; i < 10; i++) yield return wait;
        throttle = KeyCode.D;
        for (int i = 0; i < 60 && p.transform.position.z < center.z - 0.35f; i++) yield return wait;
        var hit = p.transform.position;
        Check(hit.y > center.y + 1f && hit.z > center.z - 0.4f && p.transform.forward.x > 0.95f,
            "ジャンプ中に車体を右へ向けて側面から壁に接触");
        for (int i = 0; i < 12; i++) yield return wait;
        Check(p.transform.position.x > hit.x + 2f && Mathf.Abs(p.transform.position.z - hit.z) < 0.1f,
            "側面で当たっても反転せず壁に沿って滑る");
        for (int i = 0; i < 20; i++) yield return wait;
        var beforeExit = p.transform.position;
        p.Camera.aroundAngle = new Vector2(45f, 12f);
        for (int i = 0; i < 8; i++) yield return wait;
        Check(p.transform.position.z < beforeExit.z - 0.15f && p.transform.position.x > beforeExit.x + 1f,
            "着地後に壁から離すとすぐに進路を変えられる");
        throttle = turn = KeyCode.None;
        wall.enabled = false;
    }

    private static System.Collections.IEnumerator CheckRamp(PlayerMoveController p, ChaserMoveController follower,
        BoxCollider track, WaitForEndOfFrame wait)
    {
        var lip = track.transform.position;
        track.center = new Vector3(0f, -0.5f, 25f);
        track.size = new Vector3(8f, 1f, 50f);
        var incline = new GameObject("RideCheckRamp") { layer = track.gameObject.layer };
        incline.transform.SetParent(track.transform, false);
        incline.transform.localRotation = Quaternion.Euler(-15f, 0f, 0f);
        var ramp = incline.AddComponent<BoxCollider>();
        ramp.center = new Vector3(0f, -0.5f, -50f);
        ramp.size = new Vector3(8f, 1f, 100f);
        foreach (float runup in new[] { 1.5f, 95f })
        {
            var start = lip - incline.transform.forward * runup;
            yield return StartDash(p, follower, start, 0f, wait);
            for (int i = 0; i < 300 && p.transform.position.z < lip.z; i++) yield return wait;
            float peak = 0f;
            var sound = Sound(p, "Tire");
            bool quiet = false;
            for (int i = 0; i < 60; i++)
            {
                peak = Mathf.Max(peak, p.transform.position.y - lip.y);
                if (p.transform.position.y > lip.y + 1f && !sound.isPlaying)
                    quiet = true;
                yield return wait;
            }
            var end = p.transform.position - lip;
            if (runup < 2f)
                Check(end.z > 5f && peak < 0.05f, "低速で坂を越えると路面に沿って進む");
            else
            {
                Check(peak > 1f && peak < 1.9f && end.z > 39f && Mathf.Abs(end.y) < 0.03f,
                    "高速で頂上から飛び出し、前進したまま着地する " + peak + " m");
                Check(quiet && sound.isPlaying, "空中で転がり音が止まり、着地で再開");
            }
            throttle = turn = KeyCode.None;
        }
        ramp.enabled = false;
        track.center = Vector3.down * 0.5f;
    }

    private static System.Collections.IEnumerator CheckSlope(PlayerMoveController p, ChaserMoveController follower)
    {
        var surface = new GameObject("RideCheck") { layer = LayerMask.NameToLayer("BackGround") };
        var center = p.transform.position + Vector3.up * 30f;
        surface.transform.position = center;
        var wait = new WaitForEndOfFrame();
        try
        {
            var ramp = surface.AddComponent<BoxCollider>();
            ramp.center = Vector3.down * 0.5f;
            yield return CheckDrift(p, follower, ramp, wait);
            yield return CheckWall(p, follower, surface, wait);
            yield return CheckRamp(p, follower, ramp, wait);
            GameMain.ConfigManager.game.DefaultMoveRun = defaultRun;
            ramp.size = new Vector3(8f, 1f, 12f);
            surface.transform.rotation = Quaternion.Euler(-14f, 0f, 0f);
            if (follower != null)
                yield return CheckRideMotion(p, follower, ramp, wait);
            for (int i = 0; i < 3; i++)
            {
                p.StopMovementImmediately();
                p.SetPos(center + Vector3.up * 0.05f);
                if (follower != null)
                    follower.SetPos(center + Vector3.left);
                p.Camera.aroundAngle = new Vector2(i * 90f, 12f);
                yield return wait;
                press = KeyCode.B;
                for (int j = 0; j < 20; j++) yield return wait;
                var board = p.transform.Find("Scooter");
                float pitch = Mathf.Asin(board.forward.y) * Mathf.Rad2Deg;
                Check(Mathf.Abs(pitch - (1 - i) * 14f) < 1f && p.transform.up.y > 0.999f,
                    "坂の向きに合わせて車体だけが傾く " + pitch);
                if (i == 0)
                {
                    throttle = KeyCode.W;
                    for (int j = 0; j < 18; j++) yield return wait;
                    throttle = KeyCode.None;
                    float release = p.transform.position.z;
                    float peak = release;
                    for (int j = 0; j < 90; j++)
                    {
                        yield return wait;
                        peak = Mathf.Max(peak, p.transform.position.z);
                    }
                    Check(peak > release + 0.1f && p.transform.position.z < peak - 0.3f &&
                        p.transform.forward.z > 0.99f, "上り坂で惰性が尽きると前を向いたまま後退");
                }
                if (i == 1)
                    Check(Mathf.Abs(p.transform.position.x - center.x) < 0.01f, "坂を横に向いたまま停止");
            }

            ramp.enabled = false;
            surface.transform.rotation = Quaternion.identity;
            for (int i = -5; i <= 5; i++)
            {
                var step = surface.AddComponent<BoxCollider>();
                step.center = new Vector3(0f, i * 0.2f - 0.5f, i * 0.4f);
                step.size = new Vector3(6f, 1f, 0.4f);
            }
            if (follower != null)
                press = KeyCode.Q;
            for (int i = 0; i < 20; i++) yield return wait;
            var scooter = p.transform.Find("Scooter");
            Check(scooter.forward.y < -0.3f &&
                (follower == null || follower.transform.position.y > p.transform.position.y + 0.1f),
                "下り階段で前輪が下がり、後席も傾く");
            int stepIndex = Mathf.RoundToInt((scooter.position.z - center.z + 0.2f) / 0.4f);
            var edge = center + new Vector3(0f, stepIndex * 0.2f, stepIndex * 0.4f - 0.2f);
            Check(Vector3.Dot(scooter.up, edge - scooter.position) < 0.02f, "車輪の間の段の角を越える");
            press = KeyCode.Space;
            for (int i = 0; i < 30; i++) yield return wait;
            Check(p.transform.position.y > center.y + 1f && Mathf.Abs(scooter.forward.y) < 0.05f,
                "ジャンプ中は下の階段に引っ張られない");

            ramp.size = new Vector3(6f, 1f, 40f);
            ramp.center = new Vector3(0f, -1.5f, -22.2f);
            ramp.enabled = true;
            yield return StartDash(p, follower, center + new Vector3(0f, -1f, -38f), 0f, wait);
            for (int i = 0; i < 200 && p.transform.position.z < center.z + 1.6f; i++) yield return wait;
            throttle = turn = KeyCode.None;
            GameMain.ConfigManager.game.DefaultMoveRun = defaultRun;
            Check(p.transform.position.z >= center.z + 1.6f && p.transform.position.y > center.y + 0.7f,
                "ダッシュで階段を引っかからずに上り切る");
        }
        finally
        {
            UnityEngine.Object.Destroy(surface);
        }
    }

    private static System.Collections.IEnumerator CheckCrest(PlayerMoveController p, ChaserMoveController follower)
    {
        var crest = new Vector3(-235.0643f, 1.119374f, 82.87958f);
        const float yaw = 2.32193f;
        var uphill = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        var wait = new WaitForEndOfFrame();
        int ground = LayerMask.GetMask("BackGround");
        foreach (int fps in new[] { 0, 30, 60, 120 })
        {
            bool runup = fps != 0;
            UnityEngine.Time.captureDeltaTime = runup ? 1f / fps : 1f / 60f;
            var start = runup ? crest - uphill * 7f - Vector3.up * 0.9544f : crest;
            p.StopMovementImmediately();
            p.SetPos(start);
            if (follower != null)
                follower.SetPos(start + Vector3.back * 1.5f);
            p.Camera.aroundAngle = new Vector2(yaw, 12f);
            yield return wait;
            yield return wait;
            press = KeyCode.B;
            yield return wait;
            yield return wait;
            if (follower != null)
            {
                press = KeyCode.Q;
                yield return wait;
                yield return wait;
            }
            var board = p.transform.Find("Scooter");
            var front = board.Find("Steering/Wheel");
            var rear = board.Find("Wheel");
            bool clear = true;
            bool tilted = false;
            if (runup)
                throttle = KeyCode.W;
            for (int i = 0; i < (runup ? fps * 3 : 30); i++)
            {
                float z = Vector3.Dot(p.transform.position - crest, uphill);
                if (z > -0.5f)
                {
                    tilted |= board.forward.y > 0.45f;
                    clear &= !Physics.CheckCapsule(front.position, rear.position, 0.115f, ground, QueryTriggerInteraction.Ignore);
                }
                if (z > 1.25f) break;
                yield return wait;
            }
            throttle = KeyCode.None;
            float moved = Vector3.Dot(p.transform.position - crest, uphill);
            Check(tilted && clear, "スケートパークの急坂で車体が傾き、車輪とデッキが路面に沈まない" +
                (runup ? "（助走あり " + fps + " fps）" : "（停止時）"));
            if (runup)
            {
                Check(moved > 1.25f && p.transform.position.y > 2.1f, "スケートパークで頂上から自動で飛び出す " + fps + " fps");
                if (follower != null)
                    Check(RidingBehind(p, follower), "坂から飛び出しても二人乗りを維持");
            }
            else
                Check(moved < -0.3f && p.transform.forward.z > 0.99f, "頂上手前で停止すると坂を後退する");
        }
    }

    public static System.Collections.IEnumerator Run()
    {
        var p = PlayerMoveController.Instance;
        if (p == null || !p.inputEnabled || p.IsHoldingNow || p.ChaserList.Count > 1 || !p.IsFieldCameraMode)
        {
            Result = "フィールドの三人称視点で手を離し、同行者を1人以下にしてください。";
            yield break;
        }
        var follower = p.ChaserList.Count == 0 ? null : p.ChaserList[0];
        var origin = p.transform.position;
        var rotation = p.transform.rotation;
        var angle = p.Camera.aroundAngle;
        var distance = p.Camera.distance;
        var companion = follower == null ? Vector3.zero : follower.transform.position;
        var facing = follower == null ? Quaternion.identity : follower.transform.rotation;
        var dt = UnityEngine.Time.captureDeltaTime;
        defaultRun = GameMain.ConfigManager.game.DefaultMoveRun;
        Result = "";
        try
        {
            var h = new Harmony(Id);
            var type = typeof(Scourt.Utility.InputUtility);
            var arg = new System.Type[] { typeof(KeyCode) };
            h.Patch(type.GetMethod("GetKeyDown", arg), null, new HarmonyMethod(typeof(RideCheck).GetMethod("Down")));
            h.Patch(type.GetMethod("GetKey", arg), null, new HarmonyMethod(typeof(RideCheck).GetMethod("Hold")));
            UnityEngine.Time.captureDeltaTime = 1f / 60f;
            var start = new Vector3(-34.937f, -1f, -121.265f);
            p.SetPos(start);
            if (follower != null)
                follower.SetPos(start + Vector3.left * 2f);
            p.Camera.aroundAngle = new Vector2(29, 5);
            p.Camera.distance = 2f;
            yield return null;
            press = KeyCode.B;
            yield return null;
            yield return null;
            Check(p.Camera.distance > 3f, "乗車時に視点が引く");
            var sound = Sound(p, "Tire");
            var motor = Sound(p, "Motor");
            Check(!sound.isPlaying && !motor.isPlaying, "乗車直後の停車中は無音");
            if (follower != null)
            {
                follower.SetPos(start + Vector3.left * 25f);
                for (int i = 0; i < 5; i++) yield return null;
                Check(Vector3.Distance(p.transform.position, follower.transform.position) > 20f,
                    "乗車中は離れたメイドがワープしない");
                press = KeyCode.Q;
                yield return null;
                yield return null;
                Check(RidingBehind(p, follower), "同行メイドが後ろに乗る");
            }
            var forward = p.transform.forward;
            throttle = KeyCode.W;
            for (int i = 0; i < 24; i++) yield return null;
            float moved = Vector3.Dot(p.transform.position - start, forward);
            Check(moved > 0.3f, "前進 " + moved);
            Check(motor.isPlaying && sound.isPlaying && sound.volume > 0f &&
                sound.outputAudioMixerGroup == GameMain.SoundManager.sePlayer.mixer.mixerGroup, "ゲームのSE設定で走行音を再生");
            float pitch = sound.pitch, volume = sound.volume;
            p.Camera.aroundAngle = new Vector2(0f, 12f);
            for (int i = 0; i < 14; i++) yield return null;
            var straight = p.transform.position;
            for (int i = 0; i < 6; i++) yield return null;
            var travel = p.transform.position - straight;
            Check(sound.pitch > pitch && sound.volume > volume, "加速で走行音が高く大きくなる");
            Check(travel.z > 0.3f && Mathf.Abs(travel.x) < 0.05f, "前進中にカメラを回すと進路が変わる");
            forward = p.transform.forward;
            turn = KeyCode.D;
            var skid = Sound(p, "Skid");
            var scrape = Sound(p, "Scrape");
            var skidStart = Sound(p, "SkidStart");
            var grip = Sound(p, "Grip");
            bool cornering = false, squeal = false;
            for (int i = 0; i < 18; i++)
            {
                yield return null;
                cornering |= scrape.isPlaying && scrape.volume > 0f;
                squeal |= skid.isPlaying || skidStart.isPlaying || grip.isPlaying;
            }
            Check(cornering && !squeal, "通常の旋回では車輪が擦れる音だけが加わる");
            float yaw = Vector3.SignedAngle(forward, p.transform.forward, Vector3.up);
            Check(yaw > 5f && yaw < 60f && Mathf.Abs(Mathf.DeltaAngle(0f, p.Camera.aroundAngle.x)) < 1f,
                "カメラを回さず右斜めに旋回 " + yaw);
            if (follower != null)
            {
                yield return new WaitForEndOfFrame();
                Check(RidingBehind(p, follower), "旋回中に後ろの位置を保つ");
            }
            turn = KeyCode.None;
            throttle = KeyCode.S;
            var before = p.transform.position;
            for (int i = 0; i < 20; i++) yield return null;
            Check(Vector3.Dot(p.transform.position - before, forward) > 0f, "制動時に即座に逆走しない");
            Check(!scrape.isPlaying, "ハンドルが戻ると旋回音が止まる");
            before = p.transform.position;
            for (int i = 0; i < 20; i++) yield return null;
            Check(Vector3.Dot(p.transform.position - before, forward) < -0.2f, "後退");
            Check(sound.isPlaying, "後退中も走行音を再生");
            throttle = KeyCode.None;
            for (int i = 0; i < 10; i++) yield return null;
            Check(sound.isPlaying && !motor.isPlaying, "惰性走行では転がり音だけが残る");
            for (int i = 0; i < 30; i++) yield return null;
            before = p.transform.position;
            for (int i = 0; i < 20; i++) yield return null;
            Check(Vector3.Distance(p.transform.position, before) < 0.01f, "平地で停止を維持");
            Check(!sound.isPlaying && !motor.isPlaying, "停止で走行音が止まる");
            yield return CheckJump(p, 1, 1, "乗車ジャンプと着地");
            yield return CheckJump(p, 3, 2, "乗車中は二段まで", follower);
            yield return CheckJump(p, 2, 2, "着地後に再び二段ジャンプ");
            if (follower != null)
            {
                press = KeyCode.Q;
                yield return null;
                yield return null;
                Check(!RidingBehind(p, follower) && p.Camera.distance > 3f, "メイドだけ降車");
                press = KeyCode.Q;
                yield return null;
                yield return null;
                Check(RidingBehind(p, follower), "再び二人乗り");
            }
            press = KeyCode.B;
            yield return null;
            yield return null;
            Check(Mathf.Abs(p.Camera.distance - 2f) < 0.01f, "降車時にズームが戻る");
            Check(sound == null || !sound.isPlaying, "降車後は走行音が残らない");
            yield return CheckJump(p, 2, 1, "徒歩では一段まで");
            before = p.transform.position;
            turn = KeyCode.A;
            for (int i = 0; i < 25; i++) yield return null;
            turn = KeyCode.None;
            Check(Vector3.Distance(p.transform.position, before) > 0.1f, "降車後は徒歩で左に移動");
            if (follower != null)
                Check(follower.Target == p && !RidingBehind(p, follower), "主人公の降車で二人乗りを解除");
            press = KeyCode.B;
            yield return null;
            yield return null;
            Check(p.Camera.distance > 3f, "再乗車");
            if (follower != null)
            {
                press = KeyCode.Q;
                yield return null;
                yield return new WaitForEndOfFrame();
                Check(RidingBehind(p, follower), "ワープ前に二人乗り");
            }
            var ground = p.transform.position;
            p.transform.position += Vector3.down * 90f;
            Physics.SyncTransforms();
            yield return null;
            yield return new WaitForEndOfFrame();
            Check(Vector3.Distance(p.transform.position, ground) < 1f && p.transform.Find("Scooter") != null &&
                (follower == null || RidingBehind(p, follower)), "場外から復帰しても乗車を維持");
            p.SetPos(start);
            yield return null;
            Check(Mathf.Abs(p.Camera.distance - 2f) < 0.01f, "ワープで降車");
            if (follower != null)
            {
                follower.SetPos(start + Vector3.left * 25f);
                for (int i = 0; i < 5; i++) yield return null;
                Check(Vector3.Distance(p.transform.position, follower.transform.position) < 3f,
                    "降車後は離れたメイドがワープする");
                var from = follower.transform.position;
                throttle = KeyCode.W;
                for (int i = 0; i < 60; i++) yield return null;
                throttle = KeyCode.None;
                Check(follower.Target == p && !RidingBehind(p, follower) &&
                    Vector3.Distance(from, follower.transform.position) > 0.1f, "ワープ後に徒歩で追従を再開");
            }
            yield return CheckSlope(p, follower);
            yield return CheckCrest(p, follower);
            Result += "完了";
        }
        finally
        {
            Harmony.UnpatchID(Id);
            throttle = turn = press = KeyCode.None;
            GameMain.ConfigManager.game.DefaultMoveRun = defaultRun;
            UnityEngine.Time.captureDeltaTime = dt;
            p.StopMovementImmediately();
            p.SetPos(origin);
            p.SetRotation(rotation);
            p.Camera.distance = distance;
            p.Camera.aroundAngle = angle;
            if (follower != null)
            {
                follower.StopMovementImmediately();
                follower.SetPos(companion);
                follower.SetRotation(facing);
            }
        }
    }
}
