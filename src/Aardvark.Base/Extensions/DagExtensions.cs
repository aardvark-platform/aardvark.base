using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;

namespace Aardvark.VRVis
{
    public static class TreeExtensions
    {
        /// <summary>
        /// Enumerates a tree iteratively in depth-first preorder.
        /// </summary>
        /// <remarks>
        /// The traversal owns every child enumerator obtained from <paramref name="subNodes"/>
        /// and disposes it on exhaustion. On early termination or failure, it disposes all
        /// remaining enumerators once, innermost first, even if a disposal throws.
        /// The first exception from this cleanup takes precedence over any pending traversal
        /// exception and is rethrown with its original stack trace after cleanup.
        /// </remarks>
        public static IEnumerable<T> DepthFirst<T>(
            this T self,
            Func<T, IEnumerable<T>> subNodes
            )
        {
            yield return self;

            var stack = new Stack<IEnumerator<T>>();
            try
            {
                stack.Push(subNodes(self).GetEnumerator());

                while (stack.Count > 0)
                {
                    var enumerator = stack.Peek();
                    if (enumerator.MoveNext())
                    {
                        var current = enumerator.Current;
                        yield return current;
                        stack.Push(subNodes(current).GetEnumerator());
                    }
                    else
                    {
                        stack.Pop().Dispose();
                    }
                }
            }
            finally
            {
                if (stack.Count > 0)
                    DisposeRemaining(stack);
            }
        }

        private static void DisposeRemaining<T>(Stack<IEnumerator<T>> stack)
        {
            ExceptionDispatchInfo firstFailure = null;
            do
            {
                var enumerator = stack.Pop();
                try
                {
                    enumerator.Dispose();
                }
                catch (Exception e)
                {
                    firstFailure ??= ExceptionDispatchInfo.Capture(e);
                }
            }
            while (stack.Count > 0);

            firstFailure?.Throw();
        }

        public static IEnumerable<T> BreadthFirst<T>(
            this T self,
            Func<T, IEnumerable<T>> subNodes
            )
        {
            yield return self;

            var queue = new Queue<IEnumerable<T>>();
            queue.Enqueue(subNodes(self));

            while (queue.Count > 0)
            {
                var nodes = queue.Dequeue();
                if (nodes == null) continue;

                foreach (var n in nodes)
                {
                    yield return n;
                    queue.Enqueue(subNodes(n));
                }
            }
        }
    }
}
