using System;
using System.Collections.Generic;
using System.Linq;

namespace CraftAndRoll
{
    // Values are stable file IDs, shared by the authored stock arrays and saves.
    public enum Part
    {
        Wheel = 0, Leg = 1, Tread = 2, Piston = 3, Hinge = 4, Latch = 5, Hub = 6, Block = 7,
        Truss = 8, Ballast = 9, Prop = 10, Wing = 11, Rotor = 12, Motor = 13, Spring = 14, Magnet = 15,
        Rocket = 16, Eject = 17, Glove = 18, Fan = 19, Balloon = 20, Pontoon = 21, Screw = 22, Ski = 23
    }

    [Serializable]
    public sealed class Item
    {
        public string id, name, note, icon;
        public int index, unlock, initial, cost, limit;
        public double mass, volume;
    }

    [Serializable]
    public sealed class Uniform
    {
        public string name, shape;
        public int stars;
    }

    [Serializable]
    public sealed class Lesson
    {
        public Piece[] parts;
        public string note;
    }

    [Serializable]
    public sealed class Badge
    {
        public string id, name, icon, rule;
    }

    [Serializable]
    public sealed class Level
    {
        public string slug, name, tip, hint, label;
        public int route;
        public Segment[] segments;
        public Piece[] start;
        public Part[] order;
        public int[] stock;
        public Lesson[] lessons;
        public Badge[] goals;
        public bool IsLab => slug.StartsWith("lab-",StringComparison.Ordinal);
        public bool IsSandbox => slug.StartsWith("sand-",StringComparison.Ordinal);
        public int Limit => IsLab ? 10 : 70;
    }

    [Serializable]
    public sealed class LevelSet { public Level[] entries; }

    [Serializable]
    public sealed class Catalog
    {
        public Item[] parts, tiles;
        public Uniform[] uniforms;
        public string[] routes;
        public Project[] defaults;
        public Track[] rooms;

        [NonSerialized] public Level[] campaign, plans, lab;
        [NonSerialized] public Dictionary<string,Item> items;
        [NonSerialized] public Dictionary<string,Level> entries;
        public Item this[Part id] => parts[(int)id];

        public static Catalog Load(Func<string,string> read, Func<string,Catalog> catalog, Func<string,LevelSet> levels)
        {
            var c=catalog(read("Catalog"));
            c.campaign=levels(read("Campaign")).entries;
            c.plans=levels(read("Blueprints")).entries;
            c.lab=levels(read("Lab")).entries;
            c.items=c.parts.Concat(c.tiles).ToDictionary(p=>p.id);
            c.entries=c.campaign.Concat(c.plans).Concat(c.lab).ToDictionary(l=>l.slug);
            if (c.parts.Length!=Parts.All.Length) throw new FormatException("Incomplete part catalog");
            foreach (var t in Parts.All)
                if (c[t].index!=(int)t || !string.Equals(c[t].id,t.ToString(),StringComparison.OrdinalIgnoreCase))
                    throw new FormatException($"Part ID mismatch: {t}");
            return c;
        }

        public Track FreeRoom(IList<Piece> parts)
        {
            bool air=parts.Any(p=>p.type==Part.Rotor);
            bool boat=!air && parts.Any(p=>p.type==Part.Screw) && !parts.Any(p=>p.Axle || p.type==Part.Prop);
            return rooms[air ? 2 : boat ? 1 : 0];
        }
    }

    public static class Parts
    {
        public static readonly Part[] All=(Part[])Enum.GetValues(typeof(Part));
        public static readonly Part[] Actions={Part.Spring,Part.Rocket,Part.Rotor,Part.Piston,Part.Hinge,Part.Latch,Part.Eject};
        public static readonly string[] DirectionNames={"вперёд","вверх","назад","вниз","к себе","от себя"};
        public static bool IsAxle(this Part t) => t==Part.Wheel || t==Part.Leg || t==Part.Tread || t==Part.Hub || t==Part.Ski;
        public static bool IsLink(this Part t) => t==Part.Piston || t==Part.Hinge;
        public static bool Aimable(this Part t) => t.IsLink() || t==Part.Spring || t==Part.Rocket || t==Part.Prop;
        public static int Directions(this Part t) => t.IsLink() ? 6 : 4;
        public static bool Holds(this Part t) => !t.IsAxle() && t!=Part.Balloon && t!=Part.Glove;
    }

    [Serializable]
    public sealed class Piece
    {
        public Part type;
        public int x, y, z, dir, stage;
        public bool locked, steer, drive;
        public bool Axle => type.IsAxle();
        public Cell Cell => new Cell(x,y,z);
        public V Position => new V(x-2.5,y+(type==Part.Hub ? .906 : type==Part.Leg ? -.58 : Axle ? .14 : 0),z*1.68);
        public int Stage => Math.Max(1,stage);
        public int Bearing => type==Part.Spring ? (dir+1)%4 : dir;
        public Piece() {}
        public Piece(Part type, Cell c)
        {
            this.type=type;
            x=c.x; y=c.y; z=c.z;
            if (Axle)
            {
                steer=x>=3 || type==Part.Tread;
                drive=x<3 || type==Part.Tread;
            }
            if (type==Part.Latch) stage=1;
        }
        public Piece Copy() => (Piece)MemberwiseClone();
        public Piece Shift(Cell delta)
        {
            var p=Copy();
            p.x+=delta.x; p.y+=delta.y; p.z+=delta.z;
            return p;
        }
        public Piece Mirror()
        {
            var p=Copy();
            p.z=-z;
            if (type.IsLink() && dir>=4) p.dir=9-dir;
            return p;
        }
        public override string ToString() => $"{type} @ {Cell}";
    }

    [Serializable]
    public sealed class Project
    {
        public int route;
        public Segment[] segments;
        public Piece[] car;
        public Project Reset() => new Project { route=route, segments=(Segment[])segments.Clone(),car=Array.Empty<Piece>() };
    }
}
