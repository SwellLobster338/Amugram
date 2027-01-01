using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection;

namespace Amugram.Services
{
    /// <summary>
    ///   A marker interface for classes that subscribe to messages.
    /// </summary>
    public interface IHandle { }

    /// <summary>
    ///   Denotes a class which can handle a particular type of message.
    /// </summary>
    /// <typeparam name = "TMessage">The type of message to handle.</typeparam>
    public interface IHandle<TMessage> : IHandle
    {  //don't use contravariance here
        /// <summary>
        ///   Handles the message.
        /// </summary>
        /// <param name = "message">The message.</param>
        void Handle(TMessage update);
    }

    /// <summary>
    ///   Enables loosely-coupled publication of and subscription to events.
    /// </summary>
    public interface IEventAggregator
    {
        /// <summary>
        /// Searches the subscribed handlers to check if we have a handler for
        /// the message type supplied.
        /// </summary>
        /// <param name="messageType">The message type to check with</param>
        /// <returns>True if any handler is found, false if not.</returns>
        bool HandlerExistsFor(Type messageType);

        /// <summary>
        ///   Subscribes an instance to all events declared through implementations of <see cref = "IHandle{T}" />
        /// </summary>
        /// <param name = "subscriber">The instance to subscribe for event publication.</param>
        void Subscribe(object subscriber);

        /// <summary>
        ///   Unsubscribes the instance from all events.
        /// </summary>
        /// <param name = "subscriber">The instance to unsubscribe.</param>
        void Unsubscribe(object subscriber);

        /// <summary>
        ///   Publishes a message.
        /// </summary>
        /// <param name = "message">The message instance.</param>
        /// <remarks>
        ///   Uses the default thread marshaller during publication.
        /// </remarks>
        void Publish(object message);
    }

    /// <summary>
    ///   Enables loosely-coupled publication of and subscription to events.
    /// </summary>
    public class EventAggregator : IEventAggregator
    {
        private static volatile string _lastPublishError;

        private static int _slowReports;
        private static int _failureReports;

        public static string LastPublishError
        {
            get => _lastPublishError;
            private set => _lastPublishError = value;
        }

        readonly List<Handler> handlers = new List<Handler>();
        private volatile Handler[] _snapshot = Array.Empty<Handler>();

        /// <summary>
        ///   Gets or sets the default publication thread marshaller.
        /// </summary>
        /// <value>
        ///   The default publication thread marshaller.
        /// </value>
        public Action<System.Action> PublicationThreadMarshaller { get; set; }

        /// <summary>
        /// Searches the subscribed handlers to check if we have a handler for
        /// the message type supplied.
        /// </summary>
        /// <param name="messageType">The message type to check with</param>
        /// <returns>True if any handler is found, false if not.</returns>
        public bool HandlerExistsFor(Type messageType)
        {
            return _snapshot.Any(handler => handler.Handles(messageType) && !handler.IsDead);
        }

        /// <summary>
        ///   Subscribes an instance to all events declared through implementations of <see cref = "IHandle{T}" />
        /// </summary>
        /// <param name = "subscriber">The instance to subscribe for event publication.</param>
        public virtual void Subscribe(object subscriber)
        {
            if (subscriber == null)
            {
                throw new ArgumentNullException("subscriber");
            }
            lock (handlers)
            {
                if (handlers.Any(x => x.Matches(subscriber)))
                {
                    return;
                }

                handlers.Add(new Handler(subscriber));
                _snapshot = handlers.ToArray();
            }
        }

        /// <summary>
        ///   Unsubscribes the instance from all events.
        /// </summary>
        /// <param name = "subscriber">The instance to unsubscribe.</param>
        public virtual void Unsubscribe(object subscriber)
        {
            if (subscriber == null)
            {
                throw new ArgumentNullException("subscriber");
            }
            lock (handlers)
            {
                var found = handlers.FirstOrDefault(x => x.Matches(subscriber));

                if (found != null)
                {
                    handlers.Remove(found);
                    _snapshot = handlers.ToArray();
                }
            }
        }

        /// <summary>
        ///   Publishes a message.
        /// </summary>
        /// <param name = "message">The message instance.</param>
        public virtual void Publish(object message)
        {
            if (message == null)
            {
                throw new ArgumentNullException("message");
            }

            // Publish uses the immutable subscription snapshot. Copy only when
            // subscriptions change, never for every TDLib update.
            var toNotify = _snapshot;

            var messageType = message.GetType();

            HashSet<Handler> dead = null;

            foreach (var handler in toNotify)
            {
                try
                {
                    if (!handler.Handle(messageType, message))
                    {
                        (dead ?? (dead = new HashSet<Handler>())).Add(handler);
                    }
                    else
                    {
                        // Do not keep showing an old error forever after the same
                        // subscriber has recovered on a later update.
                        var lastError = LastPublishError;
                        if (lastError != null && lastError.StartsWith($"{messageType.Name}>{handler.Name}:", StringComparison.Ordinal))
                        {
                            LastPublishError = null;
                        }
                    }
                }
                catch (Exception ex)
                {
                    // MethodInfo.Invoke wraps exceptions thrown by legacy IHandle<T>
                    // subscribers in TargetInvocationException. One broken subscriber
                    // must not abort delivery to every other subscriber (notably the
                    // chat/avatar UI) or a single UpdateFile can stall the whole pump.
                    var actual = ex is TargetInvocationException invocation && invocation.InnerException != null
                        ? invocation.InnerException
                        : ex;

                    LastPublishError = $"{messageType.Name}>{handler.Name}:{actual.GetType().Name}";
                    if (System.Threading.Interlocked.Increment(ref _failureReports) <= 5)
                        Amugram.Common.StartupDiagnostics.Trace("SubscriberError:" + LastPublishError
                            + " HRESULT=" + actual.HResult.ToString("X8") + " " + actual);
                    System.Diagnostics.Debug.WriteLine($"EventAggregator subscriber failed: {LastPublishError} - {actual.Message}");

                    if (handler.IsDead)
                    {
                        (dead ?? (dead = new HashSet<Handler>())).Add(handler);
                    }
                }
            }

            if (dead != null && dead.Count > 0)
            {
                lock (handlers)
                {
                    handlers.RemoveAll(x => dead.Contains(x));
                    _snapshot = handlers.ToArray();
                }
            }
        }

        class Handler
        {
            readonly WeakReference reference;
            readonly Dictionary<Type, MethodInfo> supportedHandlers = new Dictionary<Type, MethodInfo>();

            public bool IsDead
            {
                get { return reference.Target == null; }
            }

            public string Name
            {
                get { return reference.Target?.GetType().Name ?? "dead"; }
            }

            public Handler(object handler)
            {
                reference = new WeakReference(handler);

                var interfaces = handler.GetType().GetInterfaces()
                    .Where(x => typeof(IHandle).IsAssignableFrom(x) && x.IsConstructedGenericType);

                foreach (var @interface in interfaces)
                {
                    var type = @interface.GenericTypeArguments[0];
                    var method = @interface.GetMethod("Handle");
                    supportedHandlers[type] = method;
                }
            }

            public bool Matches(object instance)
            {
                return reference.Target == instance;
            }

            public bool Handle(Type messageType, object message)
            {
                var target = reference.Target;
                if (target == null)
                {
                    return false;
                }

                if (supportedHandlers.TryGetValue(messageType, out MethodInfo method))
                {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                    var began = System.Diagnostics.Stopwatch.GetTimestamp();
                    try { method.Invoke(target, new[] { message }); }
                    finally
                    {
                        var elapsed = (System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000 / System.Diagnostics.Stopwatch.Frequency;
                        if (elapsed >= 100 && System.Threading.Interlocked.Increment(ref _slowReports) <= 10)
                            Amugram.Common.StartupDiagnostics.Trace("SlowSubscriber:" + messageType.Name + ">" + target.GetType().Name + ":ms=" + elapsed);
                    }
#else
                    method.Invoke(target, new[] { message });
#endif
                }

                return true;
            }

            public bool Handles(Type messageType)
            {
                return supportedHandlers.ContainsKey(messageType);
            }
        }
    }
}
