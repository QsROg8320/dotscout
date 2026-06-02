namespace SampleProject;

/// <summary>A sample class used as a fixture for analysis tests.</summary>
public class SampleClass
{
    private int _privateField;
    private readonly string _readonlyField = "hello";

    public string Name { get; set; } = string.Empty;
    public int Value { get; private set; }

    public SampleClass() { }

    public SampleClass(string name, int value)
    {
        Name = name;
        Value = value;
    }

    public void DoSomething()
    {
        _privateField++;
    }

    public int Compute(int a, int b)
    {
        if (a > b)
            return a - b;
        return b - a;
    }

    private string FormatName() => $"{_readonlyField} {Name}";
}
