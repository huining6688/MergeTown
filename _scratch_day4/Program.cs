using System;
using System.Collections.Generic;
using MergeTown.Core.Timer;

internal static class Program
{
    private static int _failures;

    private static void Check(bool condition, string name)
    {
        if (condition) Console.WriteLine("ok   " + name);
        else { _failures++; Console.WriteLine("FAIL " + name); }
    }

    private static void Main()
    {
        TimerService svc;
        int fired;
        TimerHandle handle;

        // 1. one-shot
        svc = new TimerService(_ => { });
        fired = 0;
        svc.Schedule(1, () => fired++);
        svc.Tick(0, 0.5);
        Check(fired == 0, "one-shot not before due");
        svc.Tick(0, 0.6);
        Check(fired == 1, "one-shot at due");
        svc.Tick(0, 1);
        Check(fired == 1, "one-shot only once");
        Check(svc.ActiveCount == 0, "one-shot active count 0");

        // 2. cancel
        svc = new TimerService(_ => { });
        fired = 0;
        handle = svc.Schedule(1, () => fired++);
        Check(svc.Cancel(handle), "cancel returns true");
        Check(!svc.Cancel(handle), "cancel twice false");
        svc.Tick(0, 2);
        Check(fired == 0, "cancelled does not fire");

        // 3. repeat
        svc = new TimerService(_ => { });
        fired = 0;
        svc.Schedule(1, () => fired++, TimerFlags.Repeat, 1);
        svc.Tick(0, 3.5);
        Check(fired == 3, "repeat fires 3 times at 3.5s, got " + fired);
        Check(svc.ActiveCount == 1, "repeat active 1");
        svc.Tick(0, 0.6);
        Check(fired == 4, "repeat fires 4th");

        // 4. repeat cancels itself
        svc = new TimerService(_ => { });
        fired = 0;
        handle = default;
        handle = svc.Schedule(1, () => { fired++; svc.Cancel(handle); }, TimerFlags.Repeat, 1);
        svc.Tick(0, 10);
        Check(fired == 1, "self-cancel fires once, got " + fired);
        Check(svc.ActiveCount == 0, "self-cancel leaves empty heap");

        // 5. schedule inside callback
        svc = new TimerService(_ => { });
        fired = 0;
        svc.Schedule(1, () => svc.Schedule(0.5, () => fired++));
        svc.Tick(0, 1);
        Check(fired == 0, "nested schedule not same tick");
        svc.Tick(0, 0.6);
        Check(fired == 1, "nested schedule next tick");

        // 6. cancel another inside callback
        svc = new TimerService(_ => { });
        fired = 0;
        handle = default;
        svc.Schedule(1, () => svc.Cancel(handle));
        handle = svc.Schedule(2, () => fired++);
        svc.Tick(0, 3);
        Check(fired == 0, "victim cancelled inside callback");

        // 7. exception isolation
        var errors = new List<Exception>();
        svc = new TimerService(errors.Add);
        fired = 0;
        svc.Schedule(1, () => throw new InvalidOperationException("boom"));
        svc.Schedule(1, () => fired++);
        svc.Tick(0, 1);
        Check(errors.Count == 1, "exception captured");
        Check(fired == 1, "second timer fires after exception");

        // 8. fast-forward one-shot
        svc = new TimerService(_ => { });
        fired = 0;
        svc.Schedule(10, () => fired++);
        svc.FastForward(5);
        Check(fired == 0, "fast-forward before due");
        svc.FastForward(6);
        Check(fired == 1, "fast-forward fires overdue");
        Check(Math.Abs(svc.Now - 11) < 1e-9, "fast-forward now == 11");

        // 9. offline stamina cap
        svc = new TimerService(_ => { });
        int stamina = 0;
        handle = default;
        handle = svc.Schedule(1, () =>
        {
            stamina++;
            if (stamina >= 20) svc.Cancel(handle);
        }, TimerFlags.Repeat, 1);
        svc.FastForward(3 * 3600);
        Check(stamina == 20, "offline cap 20, got " + stamina);
        Check(svc.ActiveCount == 0, "offline cap leaves empty heap");

        // 10. argument validation
        svc = new TimerService(_ => { });
        bool threwNull = false;
        try { svc.Schedule(1, null); } catch (ArgumentNullException) { threwNull = true; }
        Check(threwNull, "null callback throws");
        bool threwRepeat = false;
        try { svc.Schedule(1, () => { }, TimerFlags.Repeat, 0); }
        catch (ArgumentException) { threwRepeat = true; }
        Check(threwRepeat, "repeat interval 0 throws");

        Console.WriteLine(_failures == 0 ? "ALL OK" : "FAILURES: " + _failures);
    }
}
