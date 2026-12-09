using UnityEngine;
using UnityEngine.UI;
using System.Net.Sockets;
using System.Text;
using System.Collections;

public class TCPClientManager : MonoBehaviour
{
    [Header("UI 组件")]
    public InputField ipInputField;
    public Button connectButton;
    public Text statusText;

    [Header("连接设置")]
    public int port = 12345;               // 固定端口
    public float reconnectInterval = 3f;   // 重连间隔

    private TcpClient tcpClient;
    private NetworkStream stream;
    private bool isConnected = false;
    private Coroutine autoConnectCoroutine;
    private string lastIp = "";

    void Start()
    {
        if (connectButton != null)
            connectButton.onClick.AddListener(OnConnectButtonClicked);

        if (statusText != null)
            statusText.text = "未连接";
        if (ipInputField != null && string.IsNullOrEmpty(ipInputField.text))
            ipInputField.text = "192.168.1.100";
    }

    // 连接按钮点击
    public void OnConnectButtonClicked()
    {
        string ip = ipInputField != null ? ipInputField.text : "";
        if (string.IsNullOrEmpty(ip))
        {
            UpdateStatus("IP 地址不能为空", Color.red);
            return;
        }
        lastIp = ip;
        if (isConnected)
        {
            CloseConnection();
        }
        if (autoConnectCoroutine != null)
        {
            StopCoroutine(autoConnectCoroutine);
            autoConnectCoroutine = null;
        }
        autoConnectCoroutine = StartCoroutine(ConnectToServer(ip, port));
    }

    // 连接协程（带超时）
    IEnumerator ConnectToServer(string ip, int port)
    {
        UpdateStatus($"正在连接 {ip}:{port}...", Color.yellow);
        tcpClient = new TcpClient();
        var result = tcpClient.BeginConnect(ip, port, null, null);
        float timeout = 5f;
        float elapsed = 0f;
        while (!result.IsCompleted && elapsed < timeout)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (result.IsCompleted)
        {
            try
            {
                tcpClient.EndConnect(result);
                stream = tcpClient.GetStream();
                isConnected = true;
                UpdateStatus($"已连接 {ip}:{port}", Color.green);
                Debug.Log("TCP 连接成功");
                autoConnectCoroutine = null;
            }
            catch (System.Exception e)
            {
                CloseConnection();
                UpdateStatus($"连接失败: {e.Message}", Color.red);
                StartAutoReconnect(ip, port);
            }
        }
        else
        {
            CloseConnection();
            UpdateStatus($"连接超时 ({timeout}秒)", Color.red);
            StartAutoReconnect(ip, port);
        }
    }

    void StartAutoReconnect(string ip, int port)
    {
        if (autoConnectCoroutine != null)
            StopCoroutine(autoConnectCoroutine);
        autoConnectCoroutine = StartCoroutine(AutoReconnectCoroutine(ip, port));
    }

    IEnumerator AutoReconnectCoroutine(string ip, int port)
    {
        while (!isConnected)
        {
            yield return new WaitForSeconds(reconnectInterval);
            if (!isConnected)
            {
                UpdateStatus("尝试重连...", Color.yellow);
                yield return ConnectToServer(ip, port);
            }
        }
        autoConnectCoroutine = null;
    }

    // 外部调用：发送数据
    public void SendData(string message)
    {
        if (!isConnected || stream == null)
        {
            Debug.LogWarning("TCP 未连接，数据未发送");
            UpdateStatus("未连接，发送失败", Color.red);
            return;
        }
        try
        {
            byte[] data = Encoding.UTF8.GetBytes(message + "\n");
            stream.Write(data, 0, data.Length);
            Debug.Log($"TCP 发送: {message}");
            // 可选：发送成功时短暂提示（可取消下一行注释）
            // UpdateStatus($"发送: {message}", Color.gray, true);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"发送失败: {e.Message}");
            UpdateStatus($"发送失败: {e.Message}", Color.red);
            CloseConnection();
            if (!string.IsNullOrEmpty(lastIp))
                StartAutoReconnect(lastIp, port);
        }
    }

    void CloseConnection()
    {
        if (stream != null)
        {
            stream.Close();
            stream = null;
        }
        if (tcpClient != null)
        {
            tcpClient.Close();
            tcpClient = null;
        }
        isConnected = false;
        UpdateStatus("已断开连接", Color.gray);
    }

    void UpdateStatus(string msg, Color color, bool temporary = false)
    {
        if (statusText != null)
        {
            statusText.text = msg;
            statusText.color = color;
            if (temporary)
                StartCoroutine(RevertStatusAfterDelay(2f));
        }
        Debug.Log($"[TCP] {msg}");
    }

    IEnumerator RevertStatusAfterDelay(float delay)
    {
        string lastMsg = statusText?.text;
        yield return new WaitForSeconds(delay);
        if (statusText != null && statusText.text == lastMsg)
        {
            statusText.text = isConnected ? $"已连接 {lastIp}:{port}" : "未连接";
            statusText.color = isConnected ? Color.green : Color.gray;
        }
    }

    void OnDestroy()
    {
        CloseConnection();
    }

    void OnApplicationQuit()
    {
        CloseConnection();
    }
}