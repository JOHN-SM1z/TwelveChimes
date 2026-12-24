using System.Collections.Generic;
using System.Linq;
using TwelveChimes.World;
using UnityEditor;
using UnityEngine;

namespace TwelveChimes.EditorTools
{
    // The faces of the talking ornaments (OrnamentFace moves them), and the garland's button box. Pictures only.
    public static partial class Stage1GreyboxBuilder
    {
        private class FaceParts
        {
            public readonly List<Transform> Eyes = new List<Transform>(), Smiles = new List<Transform>(), Mouths = new List<Transform>();
            public Mesh Eye, Smile, Mouth, Brow, Cheek;
            public Material[] EyePaint, MouthPaint;
            public Material Dark, Pink;
        }

        private static void DressFaces()
        {
            var parts = new FaceParts
            {
                Dark = Finish("RM_FaceDark", new Color(0.05f, 0.025f, 0.03f), 0.7f), Pink = Finish("RM_FacePink", new Color(0.9f, 0.36f, 0.36f), 0.7f),
            };
            Material white = Finish("RM_FaceWhite", new Color(0.93f, 0.92f, 0.88f), 0.8f);
            parts.EyePaint = new[] { white, parts.Dark, white };
            parts.MouthPaint = new[] { parts.Dark, Finish("RM_FaceTongue", new Color(0.72f, 0.2f, 0.22f), 0.6f) };
            var lab = new MeshLab(); // every part is about 1 wide and looks along +Z
            lab.Part(0).Ball(Vector3.zero, new Vector3(0.5f, 0.62f, 0.16f), 24);
            lab.Part(1).Ball(new Vector3(0f, -0.04f, 0.09f), new Vector3(0.27f, 0.34f, 0.11f), 20);
            lab.Part(2).Ball(new Vector3(0.1f, 0.11f, 0.18f), new Vector3(0.08f, 0.09f, 0.04f), 10);
            parts.Eye = lab.Fill(MeshAsset("FaceEye"));
            Mesh Line(string name, float bend, float thick)
            {
                var line = new MeshLab();
                var path = Enumerable.Range(0, 13).Select(i => { float x = i / 6f - 1f; return new Vector3(x * 0.5f, bend * x * x, 0f); }).ToArray();
                line.Tube(path, Enumerable.Range(0, 13).Select(i => thick * Mathf.Sqrt(Mathf.Max(0.08f, 1f - Mathf.Pow(i / 6f - 1f, 2f)))).ToArray(), 8);
                return line.Fill(MeshAsset(name));
            }
            parts.Smile = Line("FaceSmile", 0.26f, 0.055f);
            parts.Brow = Line("FaceBrow", -0.16f, 0.075f);
            lab = new MeshLab();
            lab.Part(0).Ball(Vector3.zero, new Vector3(0.36f, 0.34f, 0.08f), 20);
            lab.Part(1).Ball(new Vector3(0f, -0.17f, 0.05f), new Vector3(0.21f, 0.13f, 0.05f), 14);
            parts.Mouth = lab.Fill(MeshAsset("FaceMouth"));
            parts.Cheek = new MeshLab().Ball(Vector3.zero, new Vector3(0.5f, 0.4f, 0.08f), 16).Fill(MeshAsset("FaceCheek"));

            // Yaltiroq: big eyes and one raised brow, he believes nothing.
            Transform ball = GameObject.Find("Yaltiroq").transform.Find("Ball");
            ball.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(ball.position, Vector3.up));
            Paint(parts, ball, ball.position, ball.forward, ball.lossyScale.x / 2f, 0.33f, 19f, 13f, -17f, 0.52f, 0.17f, true);
            Animate(ball.parent.gameObject, "Yaltiroq", ball, parts);

            // Kosmonavt: a rosy painted face in the opening of the helmet, and the crack from 1979.
            foreach (TalkingOrnament cosmonaut in Object.FindObjectsByType<TalkingOrnament>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!cosmonaut.name.StartsWith("Kosmonavt")) continue;
                Transform figure = cosmonaut.transform.Find("Figure");
                Paint(parts, figure, figure.TransformPoint(new Vector3(0f, 0.37f, 0.088f)), figure.forward, 0.218f, 0.105f, 21f, 9f, -23f, 0.17f, 0.05f, false);
                Animate(cosmonaut.gameObject, "Kosmonavt", figure, parts);
            }

            // Soat: the same face on both sides of the clock, below the hands. The clock doesn't turn: both ways lead past it.
            Transform soat = GameObject.Find("Soat").transform;
            foreach (string side in new[] { "FrontFace", "BackFace" })
            {
                Transform dial = soat.Find(side);
                Vector3 front = dial.up, right = Vector3.Cross(Vector3.up, front);
                Vector3 at = dial.position + front * (SoatFaceSpacing * 1.6f);
                Quaternion facing = Quaternion.LookRotation(front);
                float r = SoatDiameter / 2f;
                foreach (int s in new[] { -1, 1 })
                {
                    Piece(parts.Eyes, "Eye", parts.Eye, parts.EyePaint, soat, at + right * (s * r * 0.42f) - Vector3.up * r * 0.03f, facing, r * 0.32f);
                    Piece(null, "Cheek", parts.Cheek, new[] { parts.Pink }, soat, at + right * (s * r * 0.56f) - Vector3.up * r * 0.33f, facing, r * 0.17f);
                }
                Vector3 lips = at - Vector3.up * r * 0.42f;
                Piece(parts.Smiles, "Smile", parts.Smile, new[] { parts.Dark }, soat, lips, facing, r * 0.5f);
                Piece(parts.Mouths, "Mouth", parts.Mouth, parts.MouthPaint, soat, lips, facing, r * 0.5f);
            }
            Animate(soat.gameObject, "Soat", null, parts);
        }

        // A face on something round. Angles in degrees: the eyes beside and above the middle, the mouth below it.
        private static void Paint(FaceParts p, Transform on, Vector3 middle, Vector3 front, float radius, float eye, float apart, float eyesUp, float mouthUp, float mouth, float cheek, bool doubts)
        {
            Quaternion facing = Quaternion.LookRotation(front);
            (Vector3 at, Quaternion turn) Spot(float side, float up)
            {
                Quaternion turn = facing * Quaternion.Euler(-up, side, 0f);
                return (middle + turn * Vector3.forward * (radius * 0.985f), turn);
            }
            foreach (int s in new[] { -1, 1 })
            {
                var (at, turn) = Spot(s * apart, eyesUp);
                Piece(p.Eyes, "Eye", p.Eye, p.EyePaint, on, at, turn, eye);
                float lift = doubts && s > 0 ? 9f : 0f;
                (at, turn) = Spot(s * apart * 1.05f, eyesUp + eye / radius * 48f + lift);
                Piece(null, "Brow", p.Brow, new[] { p.Dark }, on, at, turn * Quaternion.Euler(0f, 0f, -s * (doubts ? -7f + lift : 6f)), eye * 1.1f);
                (at, turn) = Spot(s * apart * 1.75f, mouthUp * 0.45f);
                Piece(null, "Cheek", p.Cheek, new[] { p.Pink }, on, at, turn, cheek);
            }
            var lips = Spot(0f, mouthUp);
            Piece(p.Smiles, "Smile", p.Smile, new[] { p.Dark }, on, lips.at, lips.turn * Quaternion.Euler(0f, 0f, doubts ? 7f : 0f), mouth);
            Piece(p.Mouths, "Mouth", p.Mouth, p.MouthPaint, on, lips.at, lips.turn, mouth);
        }

        private static void Piece(List<Transform> list, string name, Mesh mesh, Material[] paint, Transform on, Vector3 at, Quaternion turn, float size)
        {
            GameObject part = AddPart(on, name, mesh, paint[0], at, turn, size);
            var look = part.GetComponent<MeshRenderer>();
            look.sharedMaterials = paint;
            look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            list?.Add(part.transform);
        }

        private static void Animate(GameObject ornament, string speaker, Transform turns, FaceParts parts)
        {
            var face = ornament.AddComponent<OrnamentFace>();
            SetString(face, "speaker", speaker);
            if (turns != null) SetRef(face, "turns", turns);
            SetRefs(face, "eyes", parts.Eyes.ToArray());
            SetRefs(face, "smiles", parts.Smiles.ToArray());
            SetRefs(face, "mouths", parts.Mouths.ToArray());
            foreach (Transform m in parts.Mouths) m.gameObject.SetActive(false);
            parts.Eyes.Clear();
            parts.Smiles.Clear();
            parts.Mouths.Clear();
        }

        // ---------------- The garland's button ----------------

        // An old switch box of cream plastic with a red button, and a cord that lies on the floor as cords do.
        private static void DressGarlandButton()
        {
            Transform root = GameObject.Find("GarlandButton").transform;
            foreach (string old in new[] { "Box", "Cap", "Cable" }) root.Find(old).GetComponent<Renderer>().enabled = false;
            Transform box = root.Find("Box"), cap = root.Find("Cap");
            Vector3 size = box.lossyScale;
            var lab = new MeshLab();
            lab.Part(0).Box(Vector3.up * 0.1f, new Vector3(size.x, size.y - 0.2f, size.z), 0.38f);
            lab.Part(1); // dark: feet, slits and the ring round the button
            foreach (int x in new[] { -1, 1 }) foreach (int z in new[] { -1, 1 })
                lab.At(new Vector3(x * size.x * 0.38f, -size.y / 2f, z * size.z * 0.38f)).Lathe(new[] { new Vector2(0f, 0f), new Vector2(0.42f, 0f), new Vector2(0.38f, 0.32f) }, 14);
            lab.At(Vector3.zero);
            foreach (int x in new[] { -1, 1 }) for (int i = 0; i < 5; i++) lab.Box(new Vector3(x * size.x * 0.498f, -0.55f + i * 0.28f, 0f), new Vector3(0.06f, 0.11f, size.z * 0.46f), 0.02f);
            lab.At(Vector3.up * (size.y / 2f)).Lathe(new[] { new Vector2(2f, -0.05f), new Vector2(1.98f, 0.14f), new Vector2(1.86f, 0.2f), new Vector2(1.66f, 0.2f), new Vector2(1.62f, 0f) }, 36);
            GameObject body = AddPart(root, "SwitchBox", lab.Fill(MeshAsset("SwitchBox")), null, box.position, box.rotation, 1f);
            Material dark = Finish("RM_SwitchDark", new Color(0.09f, 0.075f, 0.07f), 0.5f);
            body.GetComponent<MeshRenderer>().sharedMaterials = new[] { Finish("RM_SwitchCream", new Color(0.78f, 0.7f, 0.54f), 0.62f), dark };
            var button = new MeshLab();
            button.Lathe(new[] { new Vector2(1.55f, -0.95f), new Vector2(1.55f, 0.3f), new Vector2(1.48f, 0.46f), new Vector2(1.3f, 0.56f), new Vector2(0.7f, 0.5f), new Vector2(0f, 0.47f) }, 36);
            AddPart(cap, "Look", button.Fill(MeshAsset("SwitchButton")), Finish("RM_SwitchRed", new Color(0.62f, 0.05f, 0.04f), 0.78f), cap.position, cap.rotation, 1f);

            // From the box to the trunk, with a loop on the way.
            Vector3 toTree = Vector3.ProjectOnPlane(-root.position, Vector3.up), along = toTree.normalized, side = Vector3.Cross(Vector3.up, along);
            float from = size.z / 2f - 0.1f, length = toTree.magnitude - TrunkRadius;
            var path = new List<Vector3> { Vector3.up * 0.7f + along * from };
            for (int i = 0; i <= 44; i++)
            {
                float t = i / 44f, wave = Mathf.Sin(t * Mathf.PI);
                path.Add(along * Mathf.Lerp(from + 0.9f, length, t) + side * (wave * (1.5f * Mathf.Sin(t * 8.5f) + 0.5f * Mathf.Sin(t * 17f))) + Vector3.up * 0.13f);
            }
            var cord = new MeshLab();
            cord.Tube(path, Enumerable.Repeat(0.13f, path.Count).ToArray(), 8);
            AddPart(root, "Cord", cord.Fill(MeshAsset("SwitchCord")), dark, root.position, Quaternion.identity, 1f);
        }
    }
}
