using System;

namespace SharedLibrary.Intelligence.VideoLab;

public sealed record ConvolutionalCodeResult(
    int[] DecodedBits,
    int[] Encoded,
    int FinalPathMetric,
    string Reason);

/// <summary>
/// Rate-1/2 convolutional encoder with constraint length K = 3 and
/// generator polynomials g_1 = 111 (octal 7) and g_2 = 101 (octal 5).
/// Encoding: per input bit b with shift register (s_1, s_0) (most-recent
/// previous input first):
///   out_1 = b XOR s_1 XOR s_0
///   out_2 = b XOR s_0
/// State updates as (s_1', s_0') = (b, s_1). The message is zero-tail
/// flushed so the encoder always returns to state 0. The Viterbi decoder
/// traces the minimum-Hamming-distance path through a 4-state trellis
/// and recovers the original bits with up to (d_free - 1)/2 = 2 errors
/// corrected per traceback (free distance d_free = 5 for this code).
/// </summary>
public static class ConvolutionalEncoderViterbi
{
    private const string Ns = "VL.cog.viterbi";
    private const int K = 3;
    private const int States = 1 << (K - 1);

    private static (int o1, int o2, int next) Transition(int state, int b)
    {
        int s1 = (state >> 1) & 1;
        int s0 = state & 1;
        int o1 = b ^ s1 ^ s0;
        int o2 = b ^ s0;
        int next = ((b & 1) << 1) | s1;
        return (o1, o2, next);
    }

    public static int[] Encode(int[] message)
    {
        if (message is null) throw new ArgumentNullException(nameof(message));
        var padded = new int[message.Length + (K - 1)];
        for (int i = 0; i < message.Length; i++) { if (message[i] != 0 && message[i] != 1) throw new ArgumentOutOfRangeException(nameof(message)); padded[i] = message[i]; }
        var output = new int[padded.Length * 2];
        int state = 0;
        for (int i = 0; i < padded.Length; i++)
        {
            var (o1, o2, ns) = Transition(state, padded[i]);
            output[2 * i] = o1;
            output[2 * i + 1] = o2;
            state = ns;
        }
        return output;
    }

    public static ConvolutionalCodeResult Decode(int[] received, int messageLength)
    {
        if (received is null) throw new ArgumentNullException(nameof(received));
        if (messageLength < 0) throw new ArgumentOutOfRangeException(nameof(messageLength));
        int totalBits = messageLength + (K - 1);
        if (received.Length != 2 * totalBits) throw new ArgumentException("received length mismatch.", nameof(received));

        const int INF = int.MaxValue / 4;
        var pm = new int[States]; for (int s = 0; s < States; s++) pm[s] = INF;
        pm[0] = 0;
        var traceState = new int[totalBits, States]; // predecessor state
        var traceInput = new int[totalBits, States]; // input bit taken

        for (int t = 0; t < totalBits; t++)
        {
            var newPm = new int[States]; for (int s = 0; s < States; s++) newPm[s] = INF;
            int r1 = received[2 * t], r2 = received[2 * t + 1];
            for (int s = 0; s < States; s++)
            {
                if (pm[s] >= INF) continue;
                for (int b = 0; b <= 1; b++)
                {
                    var (o1, o2, ns) = Transition(s, b);
                    int branch = (o1 ^ r1) + (o2 ^ r2);
                    int candidate = pm[s] + branch;
                    if (candidate < newPm[ns])
                    {
                        newPm[ns] = candidate;
                        traceState[t, ns] = s;
                        traceInput[t, ns] = b;
                    }
                }
            }
            pm = newPm;
        }

        // Final state must be 0 due to zero-tail.
        int finalMetric = pm[0];
        var bits = new int[totalBits];
        int curState = 0;
        for (int t = totalBits - 1; t >= 0; t--)
        {
            bits[t] = traceInput[t, curState];
            curState = traceState[t, curState];
        }
        var decoded = new int[messageLength];
        Array.Copy(bits, decoded, messageLength);

        // For diagnostic: also compute the encoded version of the decoded message.
        var encoded = Encode(decoded);
        return new ConvolutionalCodeResult(decoded, encoded, finalMetric, $"{Ns} k={messageLength}, metric={finalMetric}");
    }
}
