using System.Collections;
using System.Collections.Generic;

namespace SRMultiplayer.Ai
{
    /// <summary>
    /// Something the AI player does over many frames, step by step. A step can be another one of these, which is then done first, or a number
    /// of seconds to wait. Unlike Unity's coroutines it can be broken off anywhere, and an error in it reaches whoever runs it.
    /// </summary>
    public class Job
    {
        private const int MostSteps = 100; // in one frame: a job that goes round in circles must not hold up the game

        private readonly Stack<IEnumerator> m_Steps = new Stack<IEnumerator>();
        private float m_Wait;

        public Job(IEnumerator steps) => m_Steps.Push(steps);

        /// <summary>Goes on until the next frame is needed. Returns whether there is more to do.</summary>
        public bool Continue(float deltaTime)
        {
            m_Wait -= deltaTime;
            for (int steps = 0; m_Wait <= 0 && m_Steps.Count > 0 && steps < MostSteps; steps++)
            {
                if (!m_Steps.Peek().MoveNext())
                {
                    m_Steps.Pop();
                    continue;
                }
                switch (m_Steps.Peek().Current)
                {
                    case IEnumerator inner: m_Steps.Push(inner); break;
                    case float seconds: m_Wait = seconds; return true;
                    default: return true;
                }
            }
            return m_Steps.Count > 0;
        }
    }
}
