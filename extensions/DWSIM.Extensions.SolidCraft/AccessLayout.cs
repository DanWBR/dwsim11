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
using DWSIM.Interfaces;
using Newtonsoft.Json;

namespace DWSIM.Extensions.SolidCraft
{
    /// <summary>
    /// The access of the plant that the user drew, accepted or recognised in an imported model or a point cloud, saved
    /// with the flowsheet (key <see cref="Key"/>, open JSON, mm, Z up): platforms as outlines at a height, ladders and
    /// stairways, and the ids of DWSIM's own access the user took away. <see cref="PlantAccess.Build(PlantModel, AccessLayout, ICollection{string}, bool)"/>
    /// joins it to the access DWSIM makes.
    /// </summary>
    public class AccessLayout
    {
        public const string Key = "Plant3DAccess";

        [JsonProperty("v")] public int Version = 1;
        [JsonProperty("decks")] public List<Deck> Decks = new List<Deck>();
        [JsonProperty("ladders")] public List<Ladder> Ladders = new List<Ladder>();
        [JsonProperty("stairs")] public List<Stair> Stairs = new List<Stair>();
        /// <summary>The ids of DWSIM's rings, ladders and valve decks the user took away (they stay away when the model is built again).</summary>
        [JsonProperty("removed")] public List<string> Removed = new List<string>();

        /// <summary>A platform: its outline in plan (x, y mm, in order round it) at the height of its top.</summary>
        public class Deck
        {
            [JsonProperty("id")] public string Id;
            [JsonProperty("tag", NullValueHandling = NullValueHandling.Ignore)] public string Tag;
            [JsonProperty("source")] public string Source = PlantAccess.User;
            /// <summary>The window draws it; else it is only data over the steel of an imported model.</summary>
            [JsonProperty("drawn")] public bool Drawn = true;
            [JsonProperty("top")] public double Top;
            [JsonProperty("poly")] public List<double[]> Poly = new List<double[]>();
            [JsonProperty("handrail")] public bool Handrail = true;
            [JsonProperty("knee")] public bool KneeRail = true;
            [JsonProperty("toe")] public bool ToeBoard = true;
            /// <summary>The group of the imported model it was recognised in, if any.</summary>
            [JsonProperty("group", NullValueHandling = NullValueHandling.Ignore)] public string Group;
        }

        /// <summary>A vertical ladder: the middle of its foot (x, y, z mm), its top (z mm) and the side the climber's back is on (x, y).</summary>
        public class Ladder
        {
            [JsonProperty("id")] public string Id;
            [JsonProperty("source")] public string Source = PlantAccess.User;
            [JsonProperty("drawn")] public bool Drawn = true;
            [JsonProperty("foot")] public double[] Foot;
            [JsonProperty("top")] public double Top;
            [JsonProperty("out")] public double[] Out;
            [JsonProperty("cage")] public bool Cage;
            [JsonProperty("group", NullValueHandling = NullValueHandling.Ignore)] public string Group;
        }

        /// <summary>A stairway from the middle of its first step (x, y, z mm) to the middle of its landing edge at a deck.</summary>
        public class Stair
        {
            [JsonProperty("id")] public string Id;
            [JsonProperty("source")] public string Source = PlantAccess.User;
            [JsonProperty("drawn")] public bool Drawn = true;
            [JsonProperty("deck")] public string Deck;
            [JsonProperty("foot")] public double[] Foot;
            [JsonProperty("head")] public double[] Head;
            [JsonProperty("width")] public double Width = PlantAccess.StairWidthMm;
            [JsonProperty("group", NullValueHandling = NullValueHandling.Ignore)] public string Group;
        }

        /// <summary>Whether the user has any access of their own (drawn, accepted or recognised).</summary>
        [JsonIgnore] public bool HasOwn => Decks.Count > 0 || Ladders.Count > 0 || Stairs.Count > 0;

        [JsonIgnore] public bool IsEmpty => !HasOwn && Removed.Count == 0;

        /// <summary>A new id with a prefix ("deck", "ladder", "stair") that the layout does not use yet.</summary>
        public string NewId(string prefix)
        {
            var used = new HashSet<string>(Decks.Select(d => d.Id).Concat(Ladders.Select(l => l.Id)).Concat(Stairs.Select(s => s.Id)));
            for (var n = 1; ; n++)
            {
                var id = "user-" + prefix + "-" + n.ToString(CultureInfo.InvariantCulture);
                if (!used.Contains(id)) return id;
            }
        }

        static IDictionary<string, object> Props(IFlowsheet fs) => fs?.ExtraProperties as IDictionary<string, object>;

        /// <summary>The access the user saved with the flowsheet; an empty one when it has none or its text does not read.</summary>
        public static AccessLayout Load(IFlowsheet fs)
        {
            var props = Props(fs);
            object value;
            if (props == null || !props.TryGetValue(Key, out value) || value == null) return new AccessLayout();
            try
            {
                var a = JsonConvert.DeserializeObject<AccessLayout>(value.ToString()) ?? new AccessLayout();
                if (a.Decks == null) a.Decks = new List<Deck>();
                if (a.Ladders == null) a.Ladders = new List<Ladder>();
                if (a.Stairs == null) a.Stairs = new List<Stair>();
                if (a.Removed == null) a.Removed = new List<string>();
                a.Decks.RemoveAll(d => d?.Id == null);
                a.Ladders.RemoveAll(l => l?.Id == null);
                a.Stairs.RemoveAll(s => s?.Id == null);
                return a;
            }
            catch (Exception) { return new AccessLayout(); }
        }

        /// <summary>Saves the access with the flowsheet; an empty one takes the key away.</summary>
        public static void Save(IFlowsheet fs, AccessLayout a)
        {
            var props = Props(fs);
            if (props == null) return;
            if (a == null || a.IsEmpty) props.Remove(Key);
            else props[Key] = JsonConvert.SerializeObject(a);
        }

        /// <summary>
        /// The flowsheet objects that a group of the imported plant model stands for, when the model's view is ready
        /// (the window then draws the model there instead of DWSIM's equipment, and its own platforms with it).
        /// </summary>
        public static HashSet<string> Modelled(IFlowsheet fs)
        {
            var set = new HashSet<string>();
            try
            {
                var m = Viewer3D.ModelImport.ModelStore.Load(fs);
                if (m == null || m.Groups.Count == 0) return set;
                if (!System.IO.File.Exists(Viewer3D.ModelImport.ModelImporter.ViewPathOf(m.Model))) return set;
                foreach (var g in m.Groups)
                    if (g.Min != null && g.Max != null)
                        foreach (var o in g.Objects()) set.Add(o);
            }
            catch (Exception) { }
            return set;
        }

        /// <summary>Whether the flowsheet has an imported plant model.</summary>
        public static bool HasModel(IFlowsheet fs)
        {
            try { return Viewer3D.ModelImport.ModelStore.Load(fs) != null; }
            catch (Exception) { return false; }
        }
    }
}
