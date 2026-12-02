# Data Model: Observing a deserialization

Members in [contracts/public-api.md](contracts/public-api.md); decisions in [research.md](research.md).

```
DeserializeOptions (shared, locked once used)
  Observers       [ () => new MyObserver() , … ]        IList<Func<IObserver<Telemetry>?>>
  AsyncObservers  [ () => new MyAsyncObserver() , … ]   IList<Func<IAsyncObserver<Telemetry>?>>
        │ each factory called once per deserialization, in list order, when enumeration starts; null skips
        ▼
observed enumerator (one per deserialization)
  observers: [ async…, sync… ] in list order
```

## Observer factory

| List | Factory | Observer |
|---|---|---|
| `Observers` | `Func<IObserver<Telemetry>?>` | the BCL's `IObserver<Telemetry>` |
| `AsyncObservers` | `Func<IAsyncObserver<Telemetry>?>` | the package's `IAsyncObserver<Telemetry>` |

- Changed before the options are used; refused afterwards.
- A synchronous deserialization refuses to start while `AsyncObservers` is not empty.
- Observers are of `Telemetry`; an observer filters by type itself.

## Observed enumeration and its states

```
Created ─► Creating observers (factories run) ─► Reading ─┬─ source read ─────────► Completed (OnCompleted to all)
                                                          ├─ reading throws ──────► Faulted   (OnError(ex) to all, rethrow)
                                                          ├─ cancelled ───────────► Faulted   (OnError(OperationCanceledException))
                                                          ├─ an observer throws ──► Faulted   (OnError(its ex) to all, rethrow)
                                                          └─ disposed before end ─► Stopped   (OnError(EnumerationStoppedException))
```

- Exactly one end per observer.

## EnumerationStoppedException

Derives from `OperationCanceledException`; message says the enumeration was disposed before its source was read
completely.
