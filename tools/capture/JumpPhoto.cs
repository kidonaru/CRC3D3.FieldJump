using System.Collections;
using System.IO;
using CrcMove.Controller;
using UnityEngine;

public static class JumpPhoto
{
    public static string Status;

    public static void Take(string folder)
    {
        var player = PlayerMoveController.Instance;
        if (player == null || !player.inputEnabled || player.ChaserList.Count != 1 || Camera.main == null)
        {
            Status = "メイドを1人連れてフィールドに出て、メニューを閉じてください。";
            return;
        }
        Directory.CreateDirectory(folder);
        player.StartCoroutine(Shoot(player, folder));
    }

    private static IEnumerator Shoot(PlayerMoveController player, string folder)
    {
        var maid = player.ChaserList[0];
        var skirt = maid.maid.body0.GetComponentInChildren<DynamicSkirtBone>();
        var playerPos = player.transform.position;
        var playerRot = player.transform.rotation;
        var maidPos = maid.transform.position;
        var maidRot = maid.transform.rotation;
        var angle = player.Camera.aroundAngle;
        var distance = player.Camera.distance;
        var dt = Time.captureDeltaTime;
        var origin = new Vector3(-34.937f, -0.99998f, -121.265f);
        var direction = Quaternion.Euler(0f, 29f, 0f) * Vector3.forward;
        var box = new GameObject("撮影用の段差");
        var target = new RenderTexture(1920, 1080, 24);
        var image = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        Status = "撮影中";
        try
        {
            Time.captureDeltaTime = 1f / 60f;
            box.layer = LayerMask.NameToLayer("BackGround");
            box.transform.SetPositionAndRotation(origin + Vector3.up * 0.5f, Quaternion.LookRotation(direction));
            box.AddComponent<BoxCollider>().size = new Vector3(2f, 1f, 0.45f);
            player.StopMovementImmediately();
            maid.StopMovementImmediately();
            player.SetPos(origin + direction * 10f);
            maid.SetPos(origin - direction * 3.5f);
            maid.SetRotation(Quaternion.LookRotation(direction));
            Physics.SyncTransforms();
            if (skirt != null) skirt.PhysicsReset();
            yield return null;

            int count = 0;
            for (int i = 0; i < 150 && count < 16; i++)
            {
                yield return new WaitForEndOfFrame();
                var delta = maid.transform.position - origin;
                if (count == 0 && delta.y < 1.17f) continue;
                if (delta.y < 1.08f) break;
                if (i % 2 != 0) continue;
                var point = origin + direction * Vector3.Dot(delta, direction);
                Render(Camera.main, point, direction, target, image);
                File.WriteAllBytes(Path.Combine(folder, $"{count:D2}.jpg"), image.EncodeToJPG(97));
                count++;
            }
            Status = $"{count} 枚を保存しました。{folder}";
        }
        finally
        {
            Time.captureDeltaTime = dt;
            Object.Destroy(box);
            Object.Destroy(image);
            target.Release();
            Object.Destroy(target);
            player.SetPos(playerPos);
            player.SetRotation(playerRot);
            maid.StopMovementImmediately();
            maid.SetPos(maidPos);
            maid.SetRotation(maidRot);
            player.Camera.aroundAngle = angle;
            player.Camera.distance = distance;
            if (skirt != null) skirt.PhysicsReset();
            if (Status == "撮影中") Status = "撮影を中断しました。ゲームのログを確認してください。";
        }
    }

    private static void Render(Camera cam, Vector3 point, Vector3 direction, RenderTexture target, Texture2D image)
    {
        var active = RenderTexture.active;
        var output = cam.targetTexture;
        var position = cam.transform.position;
        var rotation = cam.transform.rotation;
        var fov = cam.fieldOfView;
        try
        {
            var side = Vector3.Cross(Vector3.up, direction);
            cam.transform.position = point + side * 3.25f + Vector3.up * 0.77f + direction * 0.65f;
            cam.transform.LookAt(point + Vector3.up * 2.98f + direction * 0.28f);
            cam.targetTexture = target;
            cam.fieldOfView = 35f;
            cam.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
        }
        finally
        {
            RenderTexture.active = active;
            cam.targetTexture = output;
            cam.fieldOfView = fov;
            cam.transform.SetPositionAndRotation(position, rotation);
        }
    }
}
