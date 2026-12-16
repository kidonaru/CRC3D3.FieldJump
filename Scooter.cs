using System.Collections.Generic;
using UnityEngine;

namespace CRC3D3.FieldJump
{
    internal sealed class Scooter
    {
        private const float Radius = .12f;
        private readonly List<Material> materials = new List<Material>();
        private readonly Transform steering, front, rear;
        internal Transform Root { get; }

        internal Scooter(Transform player)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var paint = System.Array.Find(Resources.FindObjectsOfTypeAll<Shader>(),
                s => s.name == "Universal Render Pipeline/Unlit") ?? shader;
            Material Finish(Shader surface, Color32 color)
            {
                var material = new Material(surface);
                materials.Add(material);
                material.SetColor("_BaseColor", color);
                return material;
            }

            var rubber = Finish(shader, new Color32(28, 32, 40, 255));
            rubber.SetFloat("_Smoothness", .2f);
            var alloy = Finish(shader, new Color32(73, 86, 100, 255));
            alloy.SetFloat("_Metallic", .6f);
            var pearl = Finish(paint, new Color32(219, 235, 231, 255));
            var mint = Finish(paint, new Color32(15, 215, 180, 255));
            var red = Finish(paint, new Color32(255, 35, 55, 255));

            Root = Pivot("Scooter", player, 0, 0);
            steering = Pivot("Steering", Root, 0, .42f);
            front = Wheel(steering, .055f);
            rear = Wheel(Root, -.49f);

            Box(Root, pearl, 0, .1f, -.015f, .22f, .064f, .67f);
            Box(Root, rubber, 0, .136f, -.015f, .21f, .008f, .66f);
            Box(Root, mint, 0, .085f, -.015f, .221f, .012f, .66f);
            Box(Root, pearl, 0, .21f, .354f, .086f, .25f, .067f, 35);
            Tube(Root, alloy, 0, .312f, .42f, .079f, .098f);
            for (int side = -1; side <= 1; side += 2)
            {
                Box(Root, alloy, side * .052f, .118f, -.407f, .024f, .041f, .19f);
                Box(steering, alloy, side * .052f, .198f, .027f, .024f, .19f, .041f, -19);
                Tube(steering, rubber, side * .22f, 1.23f, 0, .036f, .125f, 90);
                Tube(steering, mint, side * .154f, 1.23f, 0, .04f, .012f, 90);
            }
            Box(steering, pearl, 0, .272f, 0, .13f, .035f, .054f);
            Box(Root, alloy, 0, .2f, -.366f, .092f, .174f, .022f, -34);
            Box(Root, alloy, 0, .262f, -.493f, .092f, .018f, .178f);
            Box(Root, red, 0, .257f, -.582f, .076f, .026f, .016f);

            Tube(steering, pearl, 0, .786f, 0, .049f, .88f);
            Tube(steering, mint, 0, .382f, 0, .053f, .043f);
            Tube(steering, alloy, 0, 1.23f, 0, .029f, .54f, 90);
            Box(steering, rubber, 0, 1.224f, 0, .096f, .065f, .083f, 12);
            Box(steering, mint, 0, 1.254f, -.014f, .054f, .006f, .025f, 12);
            Box(steering, pearl, 0, 1.215f, .043f, .075f, .031f, .014f);

            Transform Wheel(Transform parent, float z)
            {
                var wheel = Pivot("Wheel", parent, Radius, z);
                Tube(wheel, rubber, 0, 0, 0, 2 * Radius, .072f, 90);
                Tube(wheel, mint, 0, 0, 0, .166f, .074f, 90);
                Tube(wheel, alloy, 0, 0, 0, .15f, .076f, 90);
                Tube(wheel, rubber, 0, 0, 0, .068f, .082f, 90);
                Box(wheel, mint, 0, .054f, 0, .078f, .035f, .014f);
                return wheel;
            }
        }

        private static Transform Pivot(string name, Transform parent, float y, float z)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(0, y, z);
            return pivot;
        }

        private static void Box(Transform parent, Material material, float x, float y, float z,
            float width, float height, float depth, float pitch = 0)
        {
            Part(parent, material, PrimitiveType.Cube, new Vector3(x, y, z),
                new Vector3(width, height, depth), Quaternion.Euler(pitch, 0, 0));
        }

        private static void Tube(Transform parent, Material material, float x, float y, float z,
            float diameter, float length, float roll = 0)
        {
            Part(parent, material, PrimitiveType.Cylinder, new Vector3(x, y, z),
                new Vector3(diameter, length * .5f, diameter), Quaternion.Euler(0, 0, roll));
        }

        private static void Part(Transform parent, Material material, PrimitiveType type,
            Vector3 position, Vector3 scale, Quaternion rotation)
        {
            var part = GameObject.CreatePrimitive(type);
            part.GetComponent<Collider>().enabled = false;
            part.GetComponent<Renderer>().sharedMaterial = material;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localRotation = rotation;
            part.transform.localScale = scale;
        }

        internal void Animate(float distance, float steer)
        {
            steering.localRotation = Quaternion.Euler(0, steer * 14f, 0);
            front.localRotation = rear.localRotation *= Quaternion.Euler(distance / Radius * Mathf.Rad2Deg, 0, 0);
        }

        internal void Destroy()
        {
            if (Root != null)
                Object.Destroy(Root.gameObject);
            foreach (var material in materials)
                Object.Destroy(material);
            materials.Clear();
        }
    }
}
