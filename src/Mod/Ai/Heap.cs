using System.Collections.Generic;

namespace SRMultiplayer.Ai
{
    /// <summary>Things to look at, the cheapest first.</summary>
    internal sealed class Heap<T>
    {
        private readonly List<KeyValuePair<float, T>> m_Items = new List<KeyValuePair<float, T>>();

        public int Count => m_Items.Count;

        public void Add(T thing, float cost)
        {
            m_Items.Add(new KeyValuePair<float, T>(cost, thing));
            for (int i = m_Items.Count - 1, above; i > 0 && m_Items[i].Key < m_Items[above = (i - 1) / 2].Key; i = above) Swap(i, above);
        }

        public T Take()
        {
            var first = m_Items[0].Value;
            m_Items[0] = m_Items[m_Items.Count - 1];
            m_Items.RemoveAt(m_Items.Count - 1);
            for (int i = 0; ;)
            {
                int below = 2 * i + 1;
                if (below >= m_Items.Count) break;
                if (below + 1 < m_Items.Count && m_Items[below + 1].Key < m_Items[below].Key) below++;
                if (m_Items[i].Key <= m_Items[below].Key) break;
                Swap(i, below);
                i = below;
            }
            return first;
        }

        private void Swap(int a, int b)
        {
            var item = m_Items[a];
            m_Items[a] = m_Items[b];
            m_Items[b] = item;
        }
    }
}
