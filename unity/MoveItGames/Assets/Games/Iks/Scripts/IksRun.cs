using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoveIt.Games.Iks
{
    /// <summary>What a photo shows of one player.</summary>
    public struct Verdict
    {
        /// <summary>They are in it.</summary>
        public bool There;
        /// <summary>The red mark they touch (-1 none), with what, and where on that part: along it, and beside it (parts of its length).</summary>
        public int Touched;
        public Part Part;
        public Vector2 At, On;
        /// <summary>The Os of theirs, and how many they touch.</summary>
        public int Os, Got;
        public bool Clean => There && Touched < 0;
        public bool Golden => Clean && Os > 0 && Got == Os;
    }

    /// <summary>Paint on a player: which part it stays on, and where there (<see cref="Figure.Frame"/>).</summary>
    public struct Splat
    {
        public Part Part;
        public Vector2 On;
        public int Look;
        /// <summary>Seconds it has been there.</summary>
        public float Age;
    }

    /// <summary>One player's match.</summary>
    public sealed class Sitter
    {
        /// <summary>How hard their half of the page is, 0 .. 1 (the hardest) .. 2: a parent and a child each get their own.</summary>
        public float Strength;
        public readonly List<Splat> Splats = new List<Splat>();
        /// <summary>Photos without paint, the golden ones among them, all of them.</summary>
        public int Clean, Golden, Photos;
        /// <summary>Each photo: 0 painted, 1 clean, 2 golden.</summary>
        public readonly List<int> How = new List<int>();
        public Verdict Last;
        /// <summary>The golden photo just now washed one off.</summary>
        public bool Washed;
        /// <summary>A photo without paint is a point, a golden one two.</summary>
        public int Points => Clean + Golden;
    }

    /// <summary>
    /// A match of Iks!: always two players, ten photos, whoever is cleaner wins (the user, 2026-12-25: "this game should only be 2 player"). Page after page
    /// (<see cref="PageMaker"/>) is painted, lit by three lamps, photographed and judged on its photo. The same number of points after ten: up to three more photos
    /// decide. Each player's half gets harder with their clean photos and easier with their splats, so a child has a chance against a grown-up.
    /// No engine: <see cref="Step"/> and the photo's <see cref="Judge"/> come from the game.
    /// </summary>
    public sealed class IksRun
    {
        public enum Stage
        {
            /// <summary>Waiting for a page.</summary>
            Ready,
            Painting,
            /// <summary>Three lamps, one after the other.</summary>
            Lamps,
            /// <summary>The flash: the game finds the photo and judges it.</summary>
            Flash,
            /// <summary>The photo.</summary>
            Shown,
            Over,
        }

        public const int Players = 2, Photos = 10, Deciders = 3;
        /// <summary>Clean photos to the hardest page.</summary>
        const float Climb = 5f;

        public readonly Sitter[] Who = { new Sitter(), new Sitter() };
        public Stage Now { get; private set; }
        /// <summary>Seconds in this stage; since the page began.</summary>
        public float Since { get; private set; }
        public float At { get; private set; }
        public Page Page { get; private set; }
        /// <summary>The page's number, from 0.</summary>
        public int Number { get; private set; }
        /// <summary>The time a page gives is the one who needs more of it's: 0 .. 1 .. 2 (the least).</summary>
        public float Strength => Mathf.Min(Who[0].Strength, Who[1].Strength);
        /// <summary>Ten photos and the same number of points: this one decides.</summary>
        public bool Deciding => Number >= Photos && Now != Stage.Over;
        float _step;
        readonly System.Random _r;
        int _lastO = -9, _lastBar = -9;

        public IksRun(int seed)
        {
            _r = new System.Random(seed);
            Now = Stage.Ready;
        }

        /// <summary>How many lamps are lit (0 .. 3).</summary>
        public int Lamps
        {
            get
            {
                if (Now is Stage.Flash or Stage.Shown) return 3;
                if (Now != Stage.Lamps) return 0;
                float all = Page.Flash - Page.Painted, k = (At - Page.Painted) / all;
                // the last three beats are even: the flash comes where one expects it
                return k < 0.25f ? 0 : k < 0.50f ? 1 : k < 0.75f ? 2 : 3;
            }
        }

        /// <summary>What the next page should be like. New things come one at a time: the Xs, then an O, then a bar.</summary>
        public PageMaker.Wish Wish()
        {
            var w = new PageMaker.Wish { Strength = Strength, First = Number == 0 };
            if (Number == 2 || Number > 2 && Number - _lastO >= 2 && _r.NextDouble() < 0.55) w.O = true;
            if (Number == 5 || Number > 5 && Number - _lastBar >= 3 && _r.NextDouble() < 0.5) w.Bar = true;
            if (w.O) _lastO = Number;
            if (w.Bar) _lastBar = Number;
            return w;
        }

        /// <summary>What a player's own half should be like: as hard as they manage; two points or more apart, only the one behind gets Os, and on every page.</summary>
        public void Fit(int k, Stander who)
        {
            int behind = Who[1 - k].Points - Who[k].Points;
            who.Strength = Mathf.Clamp(Who[k].Strength - Mathf.Clamp(0.15f * behind, -0.3f, 0.3f), 0f, 2f);     // (a lead makes it a little harder still)
            who.O = behind >= 2 && Number >= 2 ? 1 : behind <= -2 ? -1 : 0;
        }

        public void Begin(Page page)
        {
            if (Now != Stage.Ready) return;
            Page = page;
            At = 0f;
            Go(Stage.Painting);
        }

        void Go(Stage s)
        {
            Now = s;
            Since = 0f;
        }

        public void Step(float dt)
        {
            Since += dt;
            for (int k = 0; k < Players; k++)
                for (int i = 0; i < Who[k].Splats.Count; i++)
                {
                    var p = Who[k].Splats[i];
                    p.Age += dt;
                    Who[k].Splats[i] = p;
                }
            switch (Now)
            {
                case Stage.Painting:
                    At += dt;
                    if (At >= Page.Painted) Go(Stage.Lamps);
                    break;
                case Stage.Lamps:
                    At += dt;
                    if (At >= Page.Flash) Go(Stage.Flash);
                    break;
                case Stage.Shown:
                    if (Since < _step) break;
                    Number++;
                    bool over = Number >= Photos && (Winner >= 0 || Number >= Photos + Deciders);
                    if (Number >= Photos && !over) foreach (var w in Who) w.Strength = Mathf.Min(2f, w.Strength + 0.2f);
                    Go(over ? Stage.Over : Stage.Ready);
                    break;
            }
        }

        /// <summary>How long a photo is looked at.</summary>
        public static float Look(bool painted) => painted ? 2.4f : 1.7f;

        public void Judge(params Verdict[] seen)
        {
            if (Now != Stage.Flash) return;
            bool painted = false;
            for (int k = 0; k < Players; k++)
            {
                var v = seen[k];
                var w = Who[k];
                w.Last = v;
                w.Photos++;
                w.Washed = false;
                w.Strength = Mathf.Clamp(w.Strength + (v.Clean ? 1f : -1.4f) / Climb, 0f, 2f);
                if (!v.Clean)
                {
                    painted = true;
                    if (v.There) w.Splats.Add(new Splat { Part = v.Part, On = v.On, Look = w.Photos });
                    else w.Splats.Add(new Splat { Part = Part.Torso, On = new Vector2(0.55f, 0f), Look = w.Photos });   // (not in the photo at all)
                    w.How.Add(0);
                    continue;
                }
                w.Clean++;
                if (v.Golden)
                {
                    w.Golden++;
                    if (w.Splats.Count > 0)
                    {
                        w.Splats.RemoveAt(0);
                        w.Washed = true;
                    }
                }
                w.How.Add(v.Golden ? 2 : 1);
            }
            _step = Look(painted);
            Go(Stage.Shown);
        }

        /// <summary>The photo couldn't be judged (the camera lost them in it): the same page's end once more.</summary>
        public void Again()
        {
            if (Now != Stage.Flash) return;
            At = Page.Painted;
            Go(Stage.Lamps);
        }

        /// <summary>Who is ahead: 0, 1, or -1 the same.</summary>
        public int Winner => Who[0].Points > Who[1].Points ? 0 : Who[1].Points > Who[0].Points ? 1 : -1;

        /// <summary>Judges a body on a page.</summary>
        public static Verdict See(Page page, int player, Figure body, float strength, List<Capsule> scratch)
        {
            var v = new Verdict { Touched = -1, There = body.Whole };
            if (!v.There) return v;
            body.Capsules(scratch);
            float deepest = -Mathf.Lerp(0.075f, 0.035f, strength) * body.Unit;   // (it must be in it, not beside it)
            for (int i = 0; i < page.Marks.Count; i++)
            {
                var m = page.Marks[i];
                if (m.Kind == Kind.O)
                {
                    if (m.Player != player) continue;
                    v.Os++;
                    if (m.Gap(scratch) < 0.04f * body.Unit) v.Got++;
                    continue;
                }
                float gap = m.Gap(scratch, out int c, out var at);
                if (gap >= deepest) continue;
                deepest = gap;
                v.Touched = i;
                v.Part = scratch[c].Part;
                v.At = at;
            }
            if (v.Touched >= 0) v.On = On(body, v.Part, v.At);
            return v;
        }

        /// <summary>A point of the picture as a place on a part of the body, and back.</summary>
        public static Vector2 On(Figure f, Part p, Vector2 at)
        {
            var (from, along) = f.Frame(p);
            float l = along.sqrMagnitude;
            if (l < 1e-9f) return Vector2.zero;
            var d = at - from;
            var side = new Vector2(along.y, -along.x);
            return new Vector2(Vector2.Dot(d, along) / l, Vector2.Dot(d, side) / l);
        }

        public static Vector2 Place(Figure f, in Splat s)
        {
            var (from, along) = f.Frame(s.Part);
            return from + along * s.On.x + new Vector2(along.y, -along.x) * s.On.y;
        }
    }
}
