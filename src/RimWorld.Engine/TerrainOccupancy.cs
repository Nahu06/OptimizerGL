namespace RimWorld.Engine;

public static class TerrainOccupancy
{
    private static volatile bool[] coveredCells = Array.Empty<bool>();
    private static bool[] coveringCells = Array.Empty<bool>();
    private static int width;
    private static int height;
    private static int version;

    public static int Version => version;

    public static void SetCoveredCells(bool[] cells, int newWidth, int newHeight)
    {
        bool[] newCells = cells ?? Array.Empty<bool>();
        if (newWidth == width && newHeight == height && newCells.Length == coveredCells.Length)
        {
            bool identical = true;
            for (int i = 0; i < newCells.Length; i++)
            {
                if (newCells[i] != coveredCells[i])
                {
                    identical = false;
                    break;
                }
            }

            if (identical)
            {
                return;
            }
        }

        coveringCells = newCells;
        coveredCells = newCells;
        width = newWidth;
        height = newHeight;
        version++;
    }

    public static void SetCoveringCells(bool[] covering, int newWidth, int newHeight)
    {
        coveringCells = covering ?? Array.Empty<bool>();
        width = newWidth;
        height = newHeight;
        coveredCells = DeriveCovered(coveringCells, width, height);
        version++;
    }

    public static bool SetCoveringCell(int x, int z, bool covering)
    {
        if (x < 0 || z < 0 || x >= width || z >= height || coveringCells.Length != width * height)
        {
            return false;
        }

        int index = z * width + x;
        if (coveringCells[index] == covering)
        {
            return true;
        }

        coveringCells[index] = covering;
        bool changed = false;
        changed |= UpdateDerived(x, z);
        changed |= UpdateDerived(x - 1, z);
        changed |= UpdateDerived(x + 1, z);
        changed |= UpdateDerived(x, z - 1);
        changed |= UpdateDerived(x, z + 1);
        if (changed)
        {
            version++;
        }

        return true;
    }

    private static bool UpdateDerived(int x, int z)
    {
        if (x < 0 || z < 0 || x >= width || z >= height)
        {
            return false;
        }

        int index = z * width + x;
        bool value = IsDerivedCovered(x, z);
        if (coveredCells[index] == value)
        {
            return false;
        }

        coveredCells[index] = value;
        return true;
    }

    private static bool IsDerivedCovered(int x, int z)
    {
        if (x < 1 || z < 1 || x >= width - 1 || z >= height - 1 || coveringCells.Length != width * height)
        {
            return false;
        }

        int index = z * width + x;
        return coveringCells[index]
            && coveringCells[index - 1] && coveringCells[index + 1]
            && coveringCells[index - width] && coveringCells[index + width];
    }

    private static bool[] DeriveCovered(bool[] covering, int width, int height)
    {
        bool[] covered = new bool[width * height];
        if (covering.Length != width * height)
        {
            return covered;
        }

        for (int z = 1; z < height - 1; z++)
        {
            for (int x = 1; x < width - 1; x++)
            {
                int index = z * width + x;
                covered[index] = covering[index]
                    && covering[index - 1] && covering[index + 1]
                    && covering[index - width] && covering[index + width];
            }
        }

        return covered;
    }

    public static bool IsCovered(int x, int z)
    {
        bool[] cells = coveredCells;
        if (cells.Length == 0 || x < 0 || z < 0 || x >= width || z >= height)
        {
            return false;
        }

        int index = z * width + x;
        return index < cells.Length && cells[index];
    }
}
