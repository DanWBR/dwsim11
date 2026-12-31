//    Copyright 2026 Daniel Wagner O. de Medeiros
//
//    This file is part of DWSIM.
//
//    DWSIM is free software: you can redistribute it and/or modify
//    it under the terms of the GNU General Public License as published by
//    the Free Software Foundation, either version 3 of the License, or
//    (at your option) any later version.
//
//    DWSIM is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//    GNU General Public License for more details.
//
//    You should have received a copy of the GNU General Public License
//    along with DWSIM.  If not, see <http://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DWSIM.Extensions.SolidCraft.Viewer3D.ModelImport
{
    /// <summary>
    /// The paint of a model that comes in one plain material, as many exports from analysis
    /// programs do (a white OBJ): each island takes a material by what it is, so that vessels,
    /// steel, pipes and concrete look as DWSIM draws them. The materials are named "dwsim:kind",
    /// and the 3D window puts its own textured materials in their place; another viewer of the
    /// file still shows their colors. A model with materials or textures of its own keeps them.
    /// </summary>
    public static class ModelPaint
    {
        public const string Prefix = "dwsim:";

        /// <summary>The kinds, with the colors DWSIM draws them in (sRGB) and whether they are bare metal.</summary>
        static readonly (string Kind, string Color, bool Metal)[] Kinds =
        {
            ("sphere", "#eef0f2", false),
            ("vessel", "#c9ced4", false),
            ("equipment", "#b9c0c8", false),
            ("steel", "#9aa0a6", true),
            ("pipe", "#888888", true),
            ("concrete", "#a3a39d", false)
        };

        /// <summary>Whether a model is drawn in a single plain material (or none) and nothing else.</summary>
        public static bool IsPlain(ImportedModel model)
        {
            var used = model.Parts.Where(p => p.TriangleCount > 0).Select(p => p.Material).Distinct().ToList();
            if (used.Count > 1) return false;
            if (used.Count == 0) return false;
            var m = used[0];
            if (m < 0 || m >= model.Materials.Count) return true;
            return model.Materials[m].Texture == null && model.Materials[m].AlphaMode == "OPAQUE";
        }

        /// <summary>The kind of material an island takes, by its shape and where it stands.</summary>
        public static string KindOf(Island island, double floor)
        {
            var s = island.Shape;
            var size = island.Size;
            switch (s?.Class ?? ShapeClass.Unknown)
            {
                case ShapeClass.Sphere:
                    return "sphere";
                case ShapeClass.Column:
                case ShapeClass.VerticalVessel:
                    // a slender upright of less than 1.2 m across is a leg or a post
                    return s.Radius < 0.6 ? "steel" : "vessel";
                case ShapeClass.HorizontalVessel:
                    return "vessel";
                case ShapeClass.Pipe:
                case ShapeClass.Fitting:
                    return "pipe";
                case ShapeClass.Beam:
                case ShapeClass.Plate:
                    return "steel";
                case ShapeClass.Ground:
                    return "concrete";
                case ShapeClass.Box:
                    // a low block on the floor is a foundation or a sleeper
                    return island.Min[2] - floor < 0.3 && size[2] < 1.5 ? "concrete" : "equipment";
                default:
                    return "equipment";
            }
        }

        /// <summary>
        /// The material of each triangle of each part of a plain model, with the materials of the
        /// kinds added to the model; null when the model has materials of its own.
        /// </summary>
        public static int[][] Materials(ImportedModel model, IList<Island> islands)
        {
            if (islands == null || !IsPlain(model)) return null;
            double[] min, max;
            var floor = model.Bounds(out min, out max) ? min[2] : 0.0;
            var index = new Dictionary<string, int>();
            int MaterialOf(string kind)
            {
                int k;
                if (index.TryGetValue(kind, out k)) return k;
                var spec = Kinds.First(x => x.Kind == kind);
                k = model.AddMaterial(new ModelMaterial
                {
                    Name = Prefix + kind,
                    Color = Linear(spec.Color),
                    Metallic = spec.Metal ? 0.65f : 0f,
                    Roughness = spec.Metal ? 0.38f : 0.72f
                });
                index[kind] = k;
                return k;
            }
            var result = new int[model.Parts.Count][];
            for (var p = 0; p < model.Parts.Count; p++)
            {
                result[p] = new int[model.Parts[p].TriangleCount];
                for (var t = 0; t < result[p].Length; t++) result[p][t] = model.Parts[p].Material;
            }
            foreach (var island in islands)
            {
                if (island?.Triangles == null || island.Part < 0 || island.Part >= result.Length) continue;
                var m = MaterialOf(KindOf(island, floor));
                var own = result[island.Part];
                foreach (var t in island.Triangles)
                    if (t >= 0 && t < own.Length) own[t] = m;
            }
            return result;
        }

        /// <summary>An sRGB color "#rrggbb" as linear RGBA, as glTF keeps the base color.</summary>
        static float[] Linear(string hex)
        {
            var c = new float[4];
            for (var i = 0; i < 3; i++)
            {
                var s = int.Parse(hex.Substring(1 + 2 * i, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
                c[i] = (float)(s <= 0.04045 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4));
            }
            c[3] = 1f;
            return c;
        }
    }
}
