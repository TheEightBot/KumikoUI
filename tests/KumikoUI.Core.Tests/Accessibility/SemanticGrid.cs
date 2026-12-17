using System.Text;
using KumikoUI.Core.Accessibility;
using KumikoUI.Core.Kernel;
using KumikoUI.Core.Models;
using KumikoUI.Core.Tests.Kernel;
using KumikoUI.Core.Tests.TestHelpers;

namespace KumikoUI.Core.Tests.Accessibility;

/// <summary>A grid with its accessibility tree, as a host sets them up: 400 x 300, rows and header of 30.</summary>
internal sealed class SemanticGrid
{
    public sealed class Person : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
        public void Changed(string property) => PropertyChanged?.Invoke(this, new(property));
        public string Name { get; set; } = "";
        public int Age { get; set; }
        public string City { get; set; } = "";
        public bool? Active { get; set; }
        public override string ToString() => Name;
    }

    private readonly NoOpDrawingContext _context = new();

    public SemanticGrid(int rows = 20, Action<SemanticGrid>? configure = null, float width = 400, float height = 300)
    {
        Width = width;
        Height = height;
        People = Enumerable.Range(0, rows).Select(i => new Person
        {
            Name = $"P{i:00}", Age = 20 + i % 5, City = i % 2 == 0 ? "Oslo" : "Rome", Active = i % 3 == 0,
        }).ToList();
        Source.SetColumns(
        [
            new KumikoColumn { Header = "Name", PropertyName = nameof(Person.Name), Width = 100 },
            new KumikoColumn { Header = "Age", PropertyName = nameof(Person.Age), Width = 80, ColumnType = KumikoColumnType.Numeric },
            new KumikoColumn { Header = "City", PropertyName = nameof(Person.City), Width = 90 },
            new KumikoColumn { Header = "Active", PropertyName = nameof(Person.Active), Width = 70, ColumnType = KumikoColumnType.Boolean },
        ]);
        Source.SetItems(People);
        Engine = new KumikoGridEngine(Source);
        Engine.Style.RowHeight = 30;
        Engine.Style.HeaderHeight = 30;
        configure?.Invoke(this);
        new FakeEngineHost(Engine, width, height).Attach();
        Draw();
        Elements = new KumikoGridElementSource(Engine);
        Tree = new KumikoSemanticTree(Elements);
        Tree.Changed += (KumikoSemanticTree _, in KumikoSemanticsChange change) => Changes.Add(change);
    }

    public float Width { get; }
    public float Height { get; }
    public List<Person> People { get; }
    public KumikoSource Source { get; } = new();
    public KumikoGridEngine Engine { get; }
    public KumikoGridElementSource Elements { get; }
    public KumikoSemanticTree Tree { get; }
    public List<KumikoSemanticsChange> Changes { get; } = [];

    public KumikoColumn Column(string property) => Source.Columns.First(c => c.PropertyName == property);

    public void AddColumn(KumikoColumn column) => Source.SetColumns([.. Source.Columns, column]);

    public void Draw() => Engine.Render(_context, Width, Height);

    /// <summary>Draws a frame and publishes, as a host does. Returns what was published.</summary>
    public List<KumikoSemanticsChange> Frame()
    {
        Changes.Clear();
        Draw();
        Tree.Flush();
        return Changes;
    }

    /// <summary>Starts listening and drops the first publish of the whole control.</summary>
    public SemanticGrid Listen()
    {
        Tree.HasListeners = true;
        Frame();
        Changes.Clear();
        return this;
    }

    public KumikoSemanticNode Node(KumikoSemanticId id)
    {
        Assert.True(Tree.TryGetNode(id, out var node), $"no element {id}");
        return node;
    }

    /// <summary>The cell (or, with column -1, the row) at a body row and a display column.</summary>
    public KumikoSemanticId At(int bodyRow, int column) =>
        Tree.GetItem(Tree.Root, bodyRow + 1 + Source.TopSummaryCount, column);

    public KumikoSemanticId Header(int column) => Tree.GetItem(Tree.Root, 0, column);

    public bool Do(KumikoSemanticId id, KumikoSemanticActions action, string? text = null) =>
        Tree.Perform(id, action, new KumikoSemanticActionArgs { Text = text, Origin = KumikoChangeOrigin.AssistiveTechnology });

    public List<KumikoSemanticId> Children(KumikoSemanticId parent)
    {
        var list = new List<KumikoSemanticId>();
        Tree.GetChildren(parent, list);
        return list;
    }

    /// <summary>Every realized element, parents before children.</summary>
    public List<KumikoSemanticId> Realized()
    {
        var all = new List<KumikoSemanticId>();
        void Add(KumikoSemanticId id)
        {
            all.Add(id);
            foreach (var child in Children(id)) Add(child);
        }
        Add(Tree.Root);
        return all;
    }

    /// <summary>The realized tree as indented text: role, indices, name, value, states.</summary>
    public string Dump(bool cells = true)
    {
        var text = new StringBuilder();
        void Write(KumikoSemanticId id, int depth)
        {
            var node = Node(id);
            text.Append(' ', depth * 2).Append(node.Role);
            if (node.RowIndex >= 0) text.Append($" r{node.RowIndex}");
            if (node.ColumnIndex >= 0) text.Append($" c{node.ColumnIndex}");
            if (node.Level > 0) text.Append($" L{node.Level}");
            if (node.SetSize > 0) text.Append($" {node.PositionInSet}/{node.SetSize}");
            if (node.Name is not null) text.Append($" '{node.Name}'");
            if (node.Value is not null) text.Append($" = '{node.Value}'");
            text.Append('\n');
            foreach (var child in Children(id))
                if (cells || child.Role != KumikoSemanticRole.Cell) Write(child, depth + 1);
        }
        Write(Tree.Root, 0);
        return text.ToString();
    }
}
