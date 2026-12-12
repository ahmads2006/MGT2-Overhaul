using System;
using System.Collections.Generic;
using System.Threading;

namespace MGT2_OverhaulMod.Core.Events
{
    /// <summary>
    /// Lightweight, strongly-typed, synchronous event bus enabling decoupled communication
    /// across independent mod subsystems without direct cross-referencing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Dispatch Policy:</b> Synchronous. Subscribers execute sequentially on the thread that called
    /// <see cref="Publish{TEvent}"/>. For events interacting with Unity GameObjects or UI, callers are
    /// responsible for publishing from the Unity Main Thread. Concurrent <see cref="Publish{TEvent}"/> calls
    /// from different threads execute subscriber callbacks concurrently.
    /// </para>
    /// <para>
    /// <b>Concurrency &amp; Synchronization:</b> Internal subscription storage is synchronized under a single
    /// lock boundary. Subscriber lookup, list creation, handler registration, and snapshot captures are atomic.
    /// No internal locks are held while executing subscriber callbacks, preventing deadlocks during nested
    /// or concurrent publishing.
    /// </para>
    /// <para>
    /// <b>Snapshot Semantics:</b> Each publish operation captures an atomic point-in-time snapshot of registered
    /// subscribers before invoking any callbacks. Subscription mutations made during dispatch affect subsequent
    /// dispatches, protecting active loops against collection modification.
    /// </para>
    /// </remarks>
    public class EventBus
    {
        private readonly object _lock = new object();
        private readonly Dictionary<Type, ISubscriberList> _subscriptions = new Dictionary<Type, ISubscriberList>();

        #region Internal Subscriber Storage

        private interface ISubscriberList
        {
            bool Remove(Delegate handler);
            int Count { get; }
            void Clear();
        }

        private class SubscriberList<TEvent> : ISubscriberList
        {
            private readonly List<Action<TEvent>> _handlers = new List<Action<TEvent>>();

            public int Count => _handlers.Count;

            public bool Add(Action<TEvent> handler)
            {
                if (_handlers.Contains(handler))
                    return false;

                _handlers.Add(handler);
                return true;
            }

            public bool Remove(Delegate handler)
            {
                if (handler is Action<TEvent> typedHandler)
                    return _handlers.Remove(typedHandler);

                return false;
            }

            public Action<TEvent>[] CreateSnapshot()
            {
                return _handlers.ToArray();
            }

            public void Clear()
            {
                _handlers.Clear();
            }
        }

        #endregion

        #region Subscription Handle

        /// <summary>
        /// Disposable token representing an active event subscription.
        /// Thread-safe and idempotent: disposing this handle unregisters the associated subscriber exactly once.
        /// </summary>
        public sealed class SubscriptionToken : IDisposable
        {
            private EventBus _bus;
            private readonly Type _eventType;
            private readonly Delegate _handler;
            private int _disposed; // 0 = active, 1 = disposed

            internal SubscriptionToken(EventBus bus, Type eventType, Delegate handler)
            {
                _bus = bus;
                _eventType = eventType;
                _handler = handler;
                _disposed = 0;
            }

            /// <summary>
            /// Indicates whether this subscription has already been disposed.
            /// Safe to read concurrently.
            /// </summary>
            public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

            /// <summary>
            /// Unsubscribes the associated callback from the EventBus exactly once.
            /// Concurrent or repeated calls are safe no-ops.
            /// </summary>
            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) == 0)
                {
                    _bus?.UnsubscribeInternal(_eventType, _handler);
                    _bus = null;
                }
            }
        }

        #endregion

        #region Public API

        /// <summary>
        /// Subscribes a callback to events of type <typeparamref name="TEvent"/>.
        /// List creation, lookup, and handler addition are atomic.
        /// </summary>
        /// <typeparam name="TEvent">The event type to listen for.</typeparam>
        /// <param name="handler">Callback invoked when <typeparamref name="TEvent"/> is published.</param>
        /// <returns>A <see cref="SubscriptionToken"/> used to unsubscribe, or null if registration was rejected.</returns>
        public SubscriptionToken Subscribe<TEvent>(Action<TEvent> handler)
        {
            if (handler == null)
            {
                Plugin.Log?.LogWarning($"[EventBus] Subscription rejected: handler for '{typeof(TEvent).Name}' cannot be null.");
                return null;
            }

            var eventType = typeof(TEvent);

            lock (_lock)
            {
                SubscriberList<TEvent> list;
                if (!_subscriptions.TryGetValue(eventType, out var listObj))
                {
                    list = new SubscriberList<TEvent>();
                    _subscriptions.Add(eventType, list);
                }
                else
                {
                    list = (SubscriberList<TEvent>)listObj;
                }

                if (!list.Add(handler))
                {
                    Plugin.Log?.LogWarning($"[EventBus] Duplicate subscription rejected: handler '{handler.Method.DeclaringType?.Name}.{handler.Method.Name}' is already registered for '{typeof(TEvent).Name}'.");
                    return null;
                }

                return new SubscriptionToken(this, eventType, handler);
            }
        }

        /// <summary>
        /// Manually removes an existing subscription using the original callback reference.
        /// </summary>
        /// <typeparam name="TEvent">The event type to unsubscribe from.</typeparam>
        /// <param name="handler">The callback to remove.</param>
        /// <returns>True if the subscription was found and removed; false otherwise.</returns>
        public bool Unsubscribe<TEvent>(Action<TEvent> handler)
        {
            if (handler == null)
                return false;

            return UnsubscribeInternal(typeof(TEvent), handler);
        }

        /// <summary>
        /// Synchronously publishes an event payload to all registered subscribers of type <typeparamref name="TEvent"/>.
        /// Subscribers execute sequentially on the calling thread without holding internal locks.
        /// </summary>
        /// <typeparam name="TEvent">The event type being published.</typeparam>
        /// <param name="eventData">The event payload passed to subscribers.</param>
        public void Publish<TEvent>(TEvent eventData)
        {
            Action<TEvent>[] snapshot;
            var eventType = typeof(TEvent);

            lock (_lock)
            {
                if (!_subscriptions.TryGetValue(eventType, out var listObj))
                    return;

                var list = (SubscriberList<TEvent>)listObj;
                snapshot = list.CreateSnapshot();
            }

            if (snapshot.Length == 0)
                return;

            for (int i = 0; i < snapshot.Length; i++)
            {
                var handler = snapshot[i];
                try
                {
                    handler(eventData);
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"[EventBus] Error in subscriber '{handler.Method.DeclaringType?.Name}.{handler.Method.Name}' while processing '{typeof(TEvent).Name}': {ex}");
                }
            }
        }

        /// <summary>
        /// Returns the number of active subscribers currently registered for <typeparamref name="TEvent"/>.
        /// </summary>
        public int GetSubscriberCount<TEvent>()
        {
            lock (_lock)
            {
                if (_subscriptions.TryGetValue(typeof(TEvent), out var listObj))
                    return listObj.Count;

                return 0;
            }
        }

        /// <summary>
        /// Clears all active subscriptions across all event types.
        /// </summary>
        public void Clear()
        {
            lock (_lock)
            {
                foreach (var list in _subscriptions.Values)
                {
                    list.Clear();
                }
                _subscriptions.Clear();
            }

            Plugin.Log?.LogInfo("[EventBus] All event subscriptions cleared.");
        }

        #endregion

        #region Internal Helpers

        internal bool UnsubscribeInternal(Type eventType, Delegate handler)
        {
            lock (_lock)
            {
                if (!_subscriptions.TryGetValue(eventType, out var listObj))
                    return false;

                bool removed = listObj.Remove(handler);

                // Clean up empty subscriber list atomically to prevent memory leaks and detached state
                if (listObj.Count == 0)
                {
                    _subscriptions.Remove(eventType);
                }

                return removed;
            }
        }

        #endregion
    }
}
