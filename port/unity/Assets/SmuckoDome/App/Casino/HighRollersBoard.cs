using System;
using System.Collections.Generic;
using SmuckoDome.Core.Gd;
using TMPro;
using UnityEngine;
using L = SmuckoDome.Core.Casino.CasinoLayout;
using Vec3 = System.Numerics.Vector3;

namespace SmuckoDome.App.Lobby
{
    /// <summary>
    /// The High Rollers board's face (2026-12-23): three brass frames for the night's three richest, first in the middle and higher, the rest of the
    /// server's text (the biggest win, DOWN BAD, what's paid) in small gilt letters under them; a callout takes the head's place while it's hot. It only
    /// lays out <see cref="Casino.BoardText"/>, the lines ChipsRules.BoardText writes.
    /// </summary>
    public sealed class HighRollersBoard
    {
        static readonly Color Gilt = new Color(0.90f, 0.70f, 0.38f), Pale = new Color(0.93f, 0.86f, 0.70f), Hot = new Color(1f, 0.83f, 0.42f);
        const int Small = 6;
        static readonly float[] X = { 0f, -1.36f, 1.36f }, Y = { 0.30f, 0.16f, 0.16f };
        readonly TextMeshPro?[] _name = new TextMeshPro?[3], _chips = new TextMeshPro?[3], _small = new TextMeshPro?[Small];
        readonly TextMeshPro? _head;
        public readonly GameObject Root;

        public HighRollersBoard(Transform parent)
        {
            Root = new GameObject("high rollers");
            Root.transform.SetParent(parent, false);
            var mid = L.At(CasinoRoom.HighRollers + new Vec3(0, 1.9f, 0.036f));
            TextMeshPro? Line(float x, float y, float h, Color c, float off = 0.004f) => LoungeKit.Letters(Root.transform, mid + new Vec3(x, y, off), new Vec3(0, 0, 1), new Vec3(0, 1, 0), h, c);
            _head = Line(0, 0.88f, 0.21f, Gilt);
            for (int i = 0; i < 3; i++)
            {
                float k = i == 0 ? 1.12f : 1f;
                CasinoRoom.NamePlate(Root.transform, mid + new Vec3(X[i], Y[i], 0), PlateW * k, PlateH * k);
                Line(X[i], Y[i] + 0.21f * k, 0.15f * k, Gilt, 0.03f)!.text = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                _name[i] = Line(X[i], Y[i] + 0.02f * k, 0.15f * k, Pale, 0.03f);
                _chips[i] = Line(X[i], Y[i] - 0.18f * k, 0.13f * k, Gilt, 0.03f);
            }
            for (int i = 0; i < Small; i++)
                _small[i] = Line(0, -0.42f - i * 0.118f, 0.098f, Pale);
        }

        const float PlateW = 1.10f, PlateH = 0.62f;

        public void Show(string text)
        {
            string head = "HIGH ROLLERS";
            var rows = new List<(string Name, string Chips)>();
            var rest = new List<string>();
            var ls = text.Split('\n');
            for (int i = 0; i < ls.Length; i++)
            {
                string s = ls[i];
                if (s == "JUST NOW" && i + 1 < ls.Length)
                {
                    head = ls[++i];
                    continue;
                }
                if (s == "" || s == "HIGH ROLLERS" || s == "tonight")
                    continue;
                // ("2. Name  1,500")
                int gap = s.LastIndexOf("  ", StringComparison.Ordinal);
                if (rows.Count < 3 && gap > 3 && s.StartsWith((rows.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + ". ", StringComparison.Ordinal))
                    rows.Add((s.Substring(3, gap - 3), s.Substring(gap + 2)));
                else
                    rest.Add(s);
            }
            Set(_head, head, 3.9f, 0.21f);
            if (_head != null)
                _head.color = head == "HIGH ROLLERS" ? Gilt : Hot;
            for (int i = 0; i < 3; i++)
            {
                float k = i == 0 ? 1.12f : 1f;
                Set(_name[i], i < rows.Count ? rows[i].Name : "", (PlateW - 0.12f) * k, 0.15f * k);
                Set(_chips[i], i < rows.Count ? rows[i].Chips : "", (PlateW - 0.12f) * k, 0.13f * k);
            }
            for (int i = 0; i < Small; i++)
                Set(_small[i], i < rest.Count ? rest[i] : "", 3.9f, 0.098f);
        }

        /// <summary>The line, h tall, or smaller when it wouldn't fit.</summary>
        static void Set(TextMeshPro? t, string s, float wide, float h)
        {
            if (t == null)
                return;
            t.text = s;
            t.fontSize = h * 10f;
            float w = s == "" ? 0f : t.GetPreferredValues(s).x;
            if (w > wide)
                t.fontSize *= wide / w;
        }
    }
}
