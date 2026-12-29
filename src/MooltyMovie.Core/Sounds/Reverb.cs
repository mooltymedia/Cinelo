namespace MooltyMovie.Core.Sounds;

internal static class Reverb
{
    private const int Rate = SoundSynthesizer.SampleRate;

    public static void Apply(float[] left, float[] right, double amount, double decaySeconds)
    {
        var roomLength = (int)(decaySeconds * 1.1 * Rate);
        var size = 1;
        while (size < left.Length + roomLength)
        {
            size *= 2;
        }

        var (roomReal, roomImaginary) = CreateRoom(size, roomLength, decaySeconds);
        var real = new double[size];
        var imaginary = new double[size];
        for (var index = 0; index < left.Length; index++)
        {
            real[index] = left[index];
            imaginary[index] = right[index];
        }

        var cosines = new double[size / 2];
        var sines = new double[size / 2];
        for (var index = 0; index < cosines.Length; index++)
        {
            (sines[index], cosines[index]) = Math.SinCos(-2 * Math.PI * index / size);
        }

        Transform(roomReal, roomImaginary, cosines, sines);
        Transform(real, imaginary, cosines, sines);

        var wetReal = new double[size];
        var wetImaginary = new double[size];
        for (var index = 0; index < size; index++)
        {
            var mirror = (size - index) & (size - 1);
            var (leftReal, leftImaginary, rightReal, rightImaginary) = Split(real, imaginary, index, mirror);
            var (firstReal, firstImaginary, secondReal, secondImaginary) = Split(roomReal, roomImaginary, index, mirror);
            wetReal[index] = (leftReal * firstReal) - (leftImaginary * firstImaginary) - ((rightReal * secondImaginary) + (rightImaginary * secondReal));
            wetImaginary[index] = (leftReal * firstImaginary) + (leftImaginary * firstReal) + ((rightReal * secondReal) - (rightImaginary * secondImaginary));
        }

        Transform(wetImaginary, wetReal, cosines, sines);
        for (var index = 0; index < left.Length; index++)
        {
            left[index] += (float)(wetReal[index] / size * amount);
            right[index] += (float)(wetImaginary[index] / size * amount);
        }
    }

    private static (double LeftReal, double LeftImaginary, double RightReal, double RightImaginary) Split(double[] real, double[] imaginary, int index, int mirror) =>
        ((real[index] + real[mirror]) / 2,
        (imaginary[index] - imaginary[mirror]) / 2,
        (imaginary[index] + imaginary[mirror]) / 2,
        (real[mirror] - real[index]) / 2);

    private static (double[] Left, double[] Right) CreateRoom(int size, int length, double decaySeconds)
    {
        var random = new Random(1895);
        var left = new double[size];
        var right = new double[size];
        foreach (var channel in new[] { left, right })
        {
            double low = 0;
            double middle = 0;
            double energy = 0;
            for (var index = 0; index < length; index++)
            {
                var time = (double)index / Rate;
                var noise = (random.NextDouble() * 2) - 1;
                low += 0.09 * (noise - low);
                middle += 0.42 * (noise - middle);
                var value = (low * 2.2 * Math.Exp(-6.9 * time / decaySeconds))
                    + ((middle - low) * Math.Exp(-6.9 * time / (decaySeconds * 0.75)))
                    + ((noise - middle) * 0.5 * Math.Exp(-6.9 * time / (decaySeconds * 0.3)));
                channel[index] = value * Math.Clamp((time - 0.012) / 0.03, 0, 1);
            }

            for (var reflection = 0; reflection < 9; reflection++)
            {
                var position = (int)((0.009 + (random.NextDouble() * 0.06)) * Rate);
                channel[position] += (random.Next(2) == 0 ? -1 : 1) * 1.6 * Math.Exp(-reflection * 0.2);
            }

            for (var index = 0; index < length; index++)
            {
                energy += channel[index] * channel[index];
            }

            var scale = 1 / Math.Sqrt(energy);
            for (var index = 0; index < length; index++)
            {
                channel[index] *= scale;
            }
        }

        return (left, right);
    }

    private static void Transform(double[] real, double[] imaginary, double[] cosines, double[] sines)
    {
        var size = real.Length;
        for (int index = 1, reversed = 0; index < size; index++)
        {
            var bit = size >> 1;
            for (; (reversed & bit) != 0; bit >>= 1)
            {
                reversed ^= bit;
            }

            reversed ^= bit;
            if (index < reversed)
            {
                (real[index], real[reversed]) = (real[reversed], real[index]);
                (imaginary[index], imaginary[reversed]) = (imaginary[reversed], imaginary[index]);
            }
        }

        for (var half = 1; half < size; half *= 2)
        {
            var stride = size / (half * 2);
            for (var block = 0; block < size; block += half * 2)
            {
                for (var offset = 0; offset < half; offset++)
                {
                    var cosine = cosines[offset * stride];
                    var sine = sines[offset * stride];
                    var first = block + offset;
                    var second = first + half;
                    var turnedReal = (real[second] * cosine) - (imaginary[second] * sine);
                    var turnedImaginary = (real[second] * sine) + (imaginary[second] * cosine);
                    real[second] = real[first] - turnedReal;
                    imaginary[second] = imaginary[first] - turnedImaginary;
                    real[first] += turnedReal;
                    imaginary[first] += turnedImaginary;
                }
            }
        }
    }
}
