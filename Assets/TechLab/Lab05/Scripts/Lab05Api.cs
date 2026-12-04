using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// Transport layer: real asynchronous HTTP, no simulated success in the client.
public static class Lab05Api
{
    [Serializable] public class Sensors
    {
        public string deviceId, deviceName, sampledUtc, condition;
        public int sample;
        public float temperatureC, voltageV, vibrationMmS;
    }
    [Serializable] public class Receipt
    {
        public bool accepted;
        public string reportId, receivedUtc;
    }
    public sealed class Response<T> where T : class
    {
        public T data;
        public long code;
        public string error;
        public bool Ok => data != null && string.IsNullOrEmpty(error);
    }

    public static IEnumerator GetSensors(string baseUrl, Action<Response<Sensors>> completed)
    {
        using (var request = UnityWebRequest.Get(baseUrl.TrimEnd('/') + "/api/sensors"))
        {
            request.SetRequestHeader("Accept", "application/json");
            yield return Execute(request, completed, s => s != null && !string.IsNullOrEmpty(s.deviceId) && s.sample > 0);
        }
    }
    public static IEnumerator PostReport(string baseUrl, Lab03Tablet.Report report, Action<Response<Receipt>> completed)
    {
        string json = JsonUtility.ToJson(report);
        using (var request = UnityWebRequest.Post(baseUrl.TrimEnd('/') + "/api/reports", json, "application/json"))
        {
            request.SetRequestHeader("Accept", "application/json");
            yield return Execute(request, completed, r => r != null && r.accepted && r.reportId == report.id);
        }
    }
    static IEnumerator Execute<T>(UnityWebRequest request, Action<Response<T>> completed, Func<T,bool> validate) where T : class
    {
        request.timeout = 6;
        request.redirectLimit = 0;
        var response = new Response<T>();
        UnityWebRequestAsyncOperation operation = null;
        try { operation = request.SendWebRequest(); }
        catch (Exception e) { response.error = e.Message; }
        if (operation == null) { completed(response); yield break; }
        yield return operation;
        response.code = request.responseCode;
        if (request.result != UnityWebRequest.Result.Success)
            response.error = string.IsNullOrEmpty(request.error) ? "Request failed" : request.error;
        else
        {
            try
            {
                response.data = JsonUtility.FromJson<T>(request.downloadHandler.text);
                if (!validate(response.data)) response.error = "Invalid JSON response or receipt";
            }
            catch (Exception e) { response.error = "JSON: " + e.Message; }
        }
        completed(response);
    }
}
