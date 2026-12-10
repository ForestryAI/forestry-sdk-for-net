# Contract: diagnostic events (R30, FR-019)

| Event source | `Forestry-StanForD` (an `EventSource` in Forestry.StanForD; name confirmed 2026-12-08) |
|---|---|

| Event | Id | Level | Payload | Written when |
|---|---|---|---|---|
| `MachineKeyNotGuid` | 1 | Warning | `machine`: the machine's `MachineUserID`, or `"the machine"` when not read yet | the machine key does not parse as a GUID and the setting is `Warn`; once per machine and document |
| `ContractNumberMissing` | 2 | Warning | `machine`: as above; `objectKey`: the object's key | an object completes without a contract number and the setting is `Warn`; once per object and document |

Never in a payload: the machine key, the contract number, names, coordinates or any other value of the document.

Listening (README):

```csharp
sealed class StanForDListener : EventListener
{
    protected override void OnEventSourceCreated(EventSource source)
    {
        if (source.Name == "Forestry-StanForD") EnableEvents(source, EventLevel.Warning);
    }

    protected override void OnEventWritten(EventWrittenEventArgs e) =>
        Console.WriteLine($"{e.EventName}: {string.Join(", ", e.Payload ?? [])}");
}
```

or `dotnet-trace collect --providers Forestry-StanForD`. A client forwarding to its logging framework listens the same
way.
