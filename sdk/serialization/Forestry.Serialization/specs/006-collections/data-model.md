# Data Model: Observing a deserialization

Members in [contracts/public-api.md](contracts/public-api.md); decisions in [research.md](research.md).

```
DeserializeOptions (shared, locked once used)
  Subscriptions       [ deserialization => deserialization.Subscribe(new MyObserver()) , … ]
  AsyncSubscriptions  [ (deserialization, ct) => deserialization.SubscribeAsync(new MyAsyncObserver(), ct) , … ]
        │ asked once per deserialization, in order, when enumeration starts
        ▼
observed enumerator (one per deserialization) = the observable
  observers: [ sync…, async… ] in subscription order
```

## Subscription factory

| Kind | Type | Called with |
|---|---|---|
| Synchronous | `Action<IObservable<Telemetry>>` | the deserialization's synchronous observable |
| Asynchronous | `Func<IAsyncObservable<Telemetry>, CancellationToken, ValueTask>` | its asynchronous observable and the enumeration's token |

- Added before the options are used; refused afterwards.
- A synchronous deserialization refuses to start while asynchronous factories exist.

## Observed enumeration and its states

```
Created ─► Subscribing (factories run) ─► Reading ─┬─ source read ─────────► Completed   (OnCompleted to all)
                                                   ├─ reading throws ──────► Faulted     (OnError(ex) to all, rethrow)
                                                   ├─ cancelled ───────────► Faulted     (OnError(OperationCanceledException))
                                                   ├─ an observer throws ──► Faulted     (OnError(its ex) to all, rethrow)
                                                   └─ disposed before end ─► Stopped     (OnError(EnumerationStoppedException))
```

- Subscribing is only possible in the Subscribing state; an unsubscribed observer hears nothing more.
- Exactly one end per observer.

## EnumerationStoppedException

Derives from `OperationCanceledException`; message says the enumeration was disposed before its source was read
completely.
