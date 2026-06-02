namespace DotScout.Domain.Enums;

public enum SymbolKind
{
    Unknown = 0,
    Class,
    Interface,
    Struct,
    Enum,
    Method,
    Type = 50,  // matches Class | Struct | Interface | Enum | Delegate
    Property,
    Field,
    Event,
    Delegate,
    Namespace,
    LocalVariable,
    Parameter
}
