using System.Text;

namespace UnityEngine
{
    public class TextAsset : Object
    {
        public byte[] bytes { get; set; }

        public string text
        {
            get
            {
                if (bytes is null)
                {
                    return null;
                }

                using var stream = new MemoryStream(bytes);
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                return reader.ReadToEnd();
            }
        }
    }
}
