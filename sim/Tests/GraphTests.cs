using System;
using System.Collections.Generic;
using System.Linq;
using SimPlanet.Saving;
using Xunit;

// The serializer on its own (sim/Planet/Save): order, free slots, sharing, depth and reading an older shape.
public class GraphTests
{
    public class Person { public string Name; public Person Friend; public List<Person> Known = new(); }
    public struct Spot { public int X, Y; }
    public class Bag
    {
        public Dictionary<Person, int> ByPerson = new();
        public HashSet<(int, int)> Spots = new();
        public HashSet<string> Words = new();
        public Dictionary<int, Spot> Places = new();
        public Queue<int> Waiting = new();
        public Stack<int> Path = new();
        public SortedDictionary<int, float[]> Years = new();
        public List<Person> People = new();
        public object Boxed;
        public IReadOnlyList<int> Numbers;
        public int? Maybe, Never;
        public double[][] Table;
        public Action Changed;          // a subscription: never saved
        public readonly int Fixed;
        public long Big;
        public ulong Huge;
        public Bag() { }
        public Bag(int fixedValue) { Fixed = fixedValue; }
    }

    private static GraphRules Rules()
    {
        var rules = new GraphRules();
        rules.Assemblies.Add(typeof(GraphTests).Assembly);
        return rules;
    }

    private static T Copy<T>(T value) => (T)GraphReader.Read(Rules(), GraphWriter.Write(Rules(), value));

    // Removing leaves slots that later entries take, last freed first. A copy must fill them the same way.
    private static void ChurnAndCompare(Bag one, Bag two)
    {
        for (int i = 0; i < 40; i++)
        {
            foreach (Bag bag in new[] { one, two })
            {
                bag.Spots.Add((1000 + i, i));
                bag.Words.Add("new " + i);
                bag.Places[1000 + i] = new Spot { X = i };
                bag.ByPerson[bag.People[i]] = i;
            }
            Assert.Equal(one.Spots.ToList(), two.Spots.ToList());
            Assert.Equal(one.Words.ToList(), two.Words.ToList());
            Assert.Equal(one.Places.Keys.ToList(), two.Places.Keys.ToList());
            Assert.Equal(one.ByPerson.Keys.Select(p => p.Name).ToList(), two.ByPerson.Keys.Select(p => p.Name).ToList());
        }
    }

    private static Bag Filled()
    {
        var bag = new Bag(7) { Boxed = 3, Numbers = new[] { 4, 5 }, Maybe = 9, Table = new[] { new[] { 1.5 }, null }, Big = -5_000_000_000, Huge = ulong.MaxValue };
        for (int i = 0; i < 200; i++) bag.People.Add(new Person { Name = "p" + i });
        for (int i = 0; i < 40; i++)
        {
            bag.ByPerson[bag.People[100 + i]] = i;
            bag.Spots.Add((i, -i));
            bag.Words.Add("w" + i);
            bag.Places[i] = new Spot { X = i, Y = 2 * i };
            bag.Waiting.Enqueue(i);
            bag.Path.Push(i);
            bag.Years[100 - i] = new[] { i * 0.5f };
        }
        foreach (int i in new[] { 3, 17, 2, 39, 20, 0 })
        {
            bag.ByPerson.Remove(bag.People[100 + i]);
            bag.Spots.Remove((i, -i));
            bag.Words.Remove("w" + i);
            bag.Places.Remove(i);
        }
        return bag;
    }

    [Fact]
    public void Collections_keep_their_order_and_their_free_slots()
    {
        Bag one = Filled(), two = Copy(one);
        Assert.Equal(one.Waiting.ToList(), two.Waiting.ToList());
        Assert.Equal(one.Path.ToList(), two.Path.ToList());
        Assert.Equal(one.Years.Keys.ToList(), two.Years.Keys.ToList());
        Assert.Equal(one.Spots.ToList(), two.Spots.ToList());
        Assert.Contains((5, -5), two.Spots);
        Assert.Equal(5, two.ByPerson[two.People[105]]);
        ChurnAndCompare(one, two);
    }

    [Fact]
    public void Values_come_back_as_they_were()
    {
        Bag two = Copy(Filled());
        Assert.Equal(3, Assert.IsType<int>(two.Boxed));
        Assert.Equal(new[] { 4, 5 }, two.Numbers);
        Assert.Equal(9, two.Maybe);
        Assert.Null(two.Never);
        Assert.Equal(1.5, two.Table[0][0]);
        Assert.Null(two.Table[1]);
        Assert.Equal(7, two.Fixed);
        Assert.Equal(-5_000_000_000, two.Big);
        Assert.Equal(ulong.MaxValue, two.Huge);
    }

    [Fact]
    public void Shared_objects_stay_shared_and_long_chains_dont_overflow()
    {
        var first = new Person { Name = "first" };
        Person last = first;
        for (int i = 0; i < 200_000; i++) last = last.Friend = new Person { Name = "n", Known = null };
        last.Friend = first;
        first.Known.Add(first);
        Person copy = Copy(first);
        Assert.Same(copy, copy.Known[0]);
        Person walk = copy;
        for (int i = 0; i < 200_001; i++) walk = walk.Friend;
        Assert.Same(copy, walk);
    }

    [Fact]
    public void Only_the_sims_types_are_made_from_a_file()
    {
        var rules = Rules();
        Assert.Throws<SaveException>(() => GraphWriter.Write(rules, new Bag { Boxed = new System.Text.StringBuilder() }));
        byte[] bytes = GraphWriter.Write(rules, new Person { Name = "x" });
        Assert.Throws<SaveException>(() => GraphReader.Read(new GraphRules(), bytes)); // an assembly it isn't told of
    }

    public class Old { public int Count = 3; public string Title = "t"; public int Gone = 4; }
    public class New { public double Total; public string Title; public string Since; }

    [Fact]
    public void An_older_shape_is_read_through_migrations_and_refused_without_them()
    {
        byte[] bytes = GraphWriter.Write(Rules(), new Old());
        GraphRules rules = Rules();
        rules.Migrations.Types[typeof(Old).FullName] = typeof(New).FullName;
        Assert.Throws<SaveException>(() => GraphReader.Read(rules, bytes)); // nothing said about its fields
        rules.Migrations.Fields[(typeof(New).FullName, "Count")] = "Total";   // renamed, and now a double
        rules.Migrations.Fields[(typeof(New).FullName, "Gone")] = null;       // dropped
        rules.Migrations.Added[(typeof(New).FullName, "Since")] = o => "from " + ((New)o).Total;
        var read = (New)GraphReader.Read(rules, bytes);
        Assert.Equal(3.0, read.Total);
        Assert.Equal("t", read.Title);
        Assert.Equal("from 3", read.Since);
    }
}
