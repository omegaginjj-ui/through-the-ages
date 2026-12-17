using System.Collections.Generic;

namespace TTA.Combat
{
    /// <summary>
    /// The single place where rules happen. Cards, relics, statuses and enemies only
    /// enqueue actions; the queue resolves them one at a time, in order.
    /// Scheduled actions (EveryTurn / AfterTurns) wait here until the player's turn starts.
    /// </summary>
    public sealed class ActionQueue
    {
        private readonly LinkedList<GameAction> pending = new LinkedList<GameAction>();
        private readonly List<Scheduled> scheduled = new List<Scheduled>();

        private sealed class Scheduled
        {
            public GameAction Action;
            public int TurnsLeft;   // AfterTurns: countdown. EveryTurn: repeats left (-1 = whole fight)
        }

        public int PendingCount => pending.Count;
        public int ScheduledCount => scheduled.Count;

        /// <summary>Adds to the back of the queue, or schedules it if its timing is not Now.</summary>
        public void Enqueue(GameAction action)
        {
            switch (action.Timing)
            {
                case ActionTiming.Now:
                    pending.AddLast(action);
                    break;
                case ActionTiming.AfterTurns:
                    scheduled.Add(new Scheduled { Action = action, TurnsLeft = System.Math.Max(1, action.Turns) });
                    break;
                case ActionTiming.EveryTurn:
                    scheduled.Add(new Scheduled { Action = action, TurnsLeft = action.Turns <= 0 ? -1 : action.Turns });
                    break;
            }
        }

        /// <summary>Jumps the line: used by reactions and triggers that must resolve before the rest.</summary>
        public void EnqueueFront(GameAction action) => pending.AddFirst(action);

        /// <summary>Resolves everything pending, including actions those actions add.</summary>
        public void ResolveAll(CombatState state, int safetyLimit = 10000)
        {
            int guard = 0;
            while (pending.Count > 0 && !state.IsOver)
            {
                var next = pending.First.Value;
                pending.RemoveFirst();
                next.Resolve(state);
                if (++guard >= safetyLimit)
                    throw new System.InvalidOperationException("Action queue loop: over " + safetyLimit + " actions in one resolve.");
            }
        }

        /// <summary>Called at the start of the player's turn: releases due scheduled actions into the queue.</summary>
        public void TickTurnStart()
        {
            for (int i = scheduled.Count - 1; i >= 0; i--)
            {
                var s = scheduled[i];
                if (s.Action.Timing == ActionTiming.AfterTurns)
                {
                    s.TurnsLeft--;
                    if (s.TurnsLeft <= 0)
                    {
                        pending.AddLast(AsNow(s.Action));
                        scheduled.RemoveAt(i);
                    }
                }
                else // EveryTurn
                {
                    pending.AddLast(AsNow(s.Action));
                    if (s.TurnsLeft > 0 && --s.TurnsLeft == 0) scheduled.RemoveAt(i);
                }
            }
        }

        public void Clear() { pending.Clear(); scheduled.Clear(); }

        private static GameAction AsNow(GameAction a)
        {
            var copy = a.Clone();
            copy.Timing = ActionTiming.Now;
            return copy;
        }
    }
}
