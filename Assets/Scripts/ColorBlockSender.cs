using UnityEngine;
using UnityEngine.UI;
using System.Text;

public class ColorBlockSender : MonoBehaviour
{
    [Header("引用")]
    public TCPClientManager tcpManager;        // 拖拽 TCPClientManager 所在物体
    public BlockColorSwitcher[] blocks;        // 拖拽 8 个方块
    public Button sendButton;                  // 发送按钮

    void Start()
    {
        if (sendButton != null)
            sendButton.onClick.AddListener(SendColors);
    }

    public void SendColors()
    {
        if (tcpManager == null)
        {
            Debug.LogError("TCPClientManager 未赋值");
            return;
        }
        if (blocks == null || blocks.Length == 0)
        {
            Debug.LogError("未拖入方块");
            return;
        }

        // 将颜色索引拼成字符串，例如 "0,2,1,3,1,0,2,3"
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < blocks.Length; i++)
        {
            if (blocks[i] != null)
                sb.Append(blocks[i].GetColorIndex());
            else
                sb.Append('0');   // 容错默认值

            if (i < blocks.Length - 1)
                sb.Append(',');
        }

        tcpManager.SendData(sb.ToString());
    }
}