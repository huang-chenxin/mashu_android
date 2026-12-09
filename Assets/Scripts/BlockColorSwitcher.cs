using UnityEngine;
using UnityEngine.UI;

public class BlockColorSwitcher : MonoBehaviour
{
    [Tooltip("顺序: 0绿, 1灰, 2蓝, 3红")]
    public Color[] colors = { Color.green, Color.gray, Color.blue, Color.red };

    private int currentIndex = 0;
    private Image blockImage;
    private Button button;

    void Awake()
    {
        blockImage = GetComponent<Image>();
        button = GetComponent<Button>();
        button.onClick.AddListener(CycleColor);
        UpdateColor();
    }

    public void CycleColor()
    {
        currentIndex = (currentIndex + 1) % colors.Length;
        UpdateColor();
    }

    void UpdateColor()
    {
        if (blockImage != null)
            blockImage.color = colors[currentIndex];
    }

    /// <summary> 供管理器读取当前颜色编号 (0-3) </summary>
    public int GetColorIndex()
    {
        return currentIndex;
    }
}