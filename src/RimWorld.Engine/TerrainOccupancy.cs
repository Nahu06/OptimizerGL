namespace RimWorld.Engine;

public static class TerrainOccupancy
{
    private static volatile bool[] coveredCells = Array.Empty<bool>();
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

        coveredCells = newCells;
        width = newWidth;
        height = newHeight;
        version++;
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
