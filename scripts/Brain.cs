using System;
using System.Linq;

// Feed-forward net of any shape, tanh everywhere. Weights are [layer][neuron][inputs..., bias].
// The last layer is always steer (-1 left, +1 right) and gas (-1 brake, +1 full).
public class Brain
{
    public readonly int[] Shape;
    public readonly float[][][] W;
    public readonly float[][] Act; // last activations of every layer, for the brain view

    Brain(float[][][] w)
    {
        W = w;
        Shape = w.Select(l => l.Length).Prepend(w[0][0].Length - 1).ToArray();
        Act = Shape.Select(n => new float[n]).ToArray();
    }

    public static Brain New(int[] shape, Random r) => new(Enumerable.Range(1, shape.Length - 1)
        .Select(l => Enumerable.Range(0, shape[l])
            .Select(_ => Enumerable.Range(0, shape[l - 1] + 1).Select(_ => (float)(r.NextDouble() * 2 - 1)).ToArray())
            .ToArray())
        .ToArray());

    // Null when saved weights don't fit the shape.
    public static Brain FromWeights(float[][][] w, int[] shape)
    {
        if (w == null || w.Length != shape.Length - 1) return null;
        for (int l = 0; l < w.Length; l++)
            if (w[l] == null || w[l].Length != shape[l + 1] || w[l].Any(n => n == null || n.Length != shape[l] + 1)) return null;
        return new Brain(w);
    }

    public float[] Think(float[] input)
    {
        Array.Copy(input, Act[0], Shape[0]);
        for (int l = 0; l < W.Length; l++)
        {
            float[] a = Act[l], o = Act[l + 1];
            for (int j = 0; j < o.Length; j++)
            {
                var w = W[l][j];
                float s = w[a.Length];
                for (int i = 0; i < a.Length; i++) s += w[i] * a[i];
                o[j] = MathF.Tanh(s);
            }
        }
        return Act[^1];
    }

    public Brain Clone() => new(W.Select(l => l.Select(n => (float[])n.Clone()).ToArray()).ToArray());

    // With chance `crossover`, mixes in the other parent's weights; then each weight has a `rate` chance of a gaussian nudge.
    public Brain Child(Brain other, Random r, float rate, float amount, float crossover)
    {
        var c = Clone();
        bool mix = r.NextDouble() < crossover;
        for (int l = 0; l < c.W.Length; l++)
            for (int j = 0; j < c.W[l].Length; j++)
                for (int i = 0; i < c.W[l][j].Length; i++)
                {
                    if (mix && r.NextDouble() < 0.5) c.W[l][j][i] = other.W[l][j][i];
                    if (r.NextDouble() < rate) c.W[l][j][i] += Gauss(r) * amount;
                }
        return c;
    }

    static float Gauss(Random r) => (float)(Math.Sqrt(-2 * Math.Log(1 - r.NextDouble())) * Math.Cos(2 * Math.PI * r.NextDouble()));
}
