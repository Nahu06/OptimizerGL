namespace OptimizerGL.AssetExtractor;

public static class Lz4Block
{
    public static byte[] Decompress(byte[] source, int sourceOffset, int sourceLength, int outputLength)
    {
        byte[] output = new byte[outputLength];
        int inputPosition = sourceOffset;
        int inputEnd = sourceOffset + sourceLength;
        int outputPosition = 0;
        while (inputPosition < inputEnd)
        {
            if (outputPosition >= outputLength)
            {
                throw new InvalidDataException("bloque LZ4 con salida extra");
            }
            int token = source[inputPosition++];
            int literalLength = token >> 4;
            if (literalLength == 15)
            {
                int extra = 255;
                while (extra == 255)
                {
                    if (inputPosition >= inputEnd)
                    {
                        throw new InvalidDataException("bloque LZ4 truncado en literales");
                    }
                    extra = source[inputPosition++];
                    literalLength += extra;
                }
            }
            if (inputPosition + literalLength > inputEnd || outputPosition + literalLength > outputLength)
            {
                throw new InvalidDataException("literal LZ4 fuera de rango");
            }
            Buffer.BlockCopy(source, inputPosition, output, outputPosition, literalLength);
            inputPosition += literalLength;
            outputPosition += literalLength;
            if (inputPosition >= inputEnd)
            {
                break;
            }
            if (inputPosition + 2 > inputEnd)
            {
                throw new InvalidDataException("offset LZ4 truncado");
            }
            int offset = source[inputPosition] | (source[inputPosition + 1] << 8);
            inputPosition += 2;
            if (offset == 0 || offset > outputPosition)
            {
                throw new InvalidDataException("offset LZ4 inválido");
            }
            int matchLength = token & 15;
            if (matchLength == 15)
            {
                int extra = 255;
                while (extra == 255)
                {
                    if (inputPosition >= inputEnd)
                    {
                        throw new InvalidDataException("bloque LZ4 truncado en coincidencia");
                    }
                    extra = source[inputPosition++];
                    matchLength += extra;
                }
            }
            matchLength += 4;
            if (outputPosition + matchLength > outputLength)
            {
                throw new InvalidDataException("coincidencia LZ4 fuera de rango");
            }
            for (int i = 0; i < matchLength; i++)
            {
                output[outputPosition] = output[outputPosition - offset];
                outputPosition++;
            }
        }
        if (outputPosition != outputLength)
        {
            throw new InvalidDataException($"bloque LZ4 incompleto: {outputPosition}/{outputLength}");
        }
        return output;
    }
}
