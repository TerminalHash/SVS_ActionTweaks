# SVS_ICSDetour

Shared native detour for `ThinkingManager.InterpersonalCommandSelection`.

That method returns `ValueTuple<int,float>`, which Harmony cannot safely
rewrite, so it is hooked natively. This library owns the single detour and a
priority-ordered handler chain; plugins subscribe instead of installing their
own detours.

## Usage

```csharp
_selection = SelectionPipeline.Subscribe(OnSelection, priority: 0);
SelectionPipeline.Warn = msg => Plugin.Log.LogWarning(msg);
```

```csharp
private static (int id, float weight)? OnSelection(
    ThinkingManager manager, SaveData.Actor actor, int id, float weight)
{
    // manager.calcTable holds every eligible command for this decision.
    return null;               // keep vanilla
}
```

Returning a tuple replaces the winner for every handler after this one.
Dispose the subscription to remove it; the detour is removed when the last
subscriber leaves.

## Contract

- Handlers run on the game thread, ascending priority.
- `actor` is never the PC-filtered proxy — filtering is the caller's job.
- `calcTable` is live and belongs to the current decision; do not keep it.
- An exception inside one handler is reported through `Warn` and does not
  stop the chain.

Not a BepInEx plugin: no `BasePlugin`, no GUID. Ship `SVS_ICSDetour.dll` next
to the plugins that reference it.
