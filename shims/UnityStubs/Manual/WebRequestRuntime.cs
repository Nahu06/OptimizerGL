namespace UnityEngine.Networking
{
    public class UnityWebRequest
    {
        public UnityWebRequest()
        {
            error = "offline";
        }

        public UnityWebRequest(string url, string method, DownloadHandler downloadHandler, UploadHandler uploadHandler)
        {
            this.url = url;
            this.method = method;
            this.downloadHandler = downloadHandler;
            this.uploadHandler = uploadHandler;
            error = "offline";
        }

        public string url { get; set; }
        public string method { get; set; }
        public bool isDone => true;
        public string error { get; set; }
        public DownloadHandler downloadHandler { get; set; }
        public UploadHandler uploadHandler { get; set; }

        public UnityWebRequestAsyncOperation SendWebRequest()
        {
            return null;
        }

        public static UnityWebRequest Get(string uri)
        {
            return new UnityWebRequest { url = uri, error = "offline" };
        }
    }
}
