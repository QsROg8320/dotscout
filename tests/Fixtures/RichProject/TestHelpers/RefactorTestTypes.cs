namespace RichProject.TestHelpers;

/// <summary>Helper types for refactoring E2E tests.</summary>
public class Counter
{
    public int count = 0;
    public string label = "default";

    public int GetCount() => count;

    public string GetLabel()
    {
        return label;
    }
}

public class MultiTypeFile
{
    public void DoWork() { }
}

public class AnotherType
{
    public void DoOtherWork() { }
}
