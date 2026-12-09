using UnityEngine;
using UnityEngine.UI;
using System;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections;
using System.Collections.Generic;
using System.IO;      // 用于文件保存调试图片
#if UNITY_ANDROID
using UnityEngine.Android;  // 安卓权限
#endif

public class MathOCR : MonoBehaviour
{
    [Header("摄像头")]
    [SerializeField] private int requestedWidth = 640;
    [SerializeField] private int requestedHeight = 480;
    [SerializeField] private RawImage previewImage;

    [Header("OCR 设置")]
    [SerializeField] private float ocrInterval = 1f;
    [SerializeField] private float binarizeThreshold = 0.5f;

    [Header("UI")]
    [SerializeField] private Text resultText;

    [Header("调试UI")]
    [SerializeField] private Text debugText;  // 拖一个Text用于显示详细日志

    private WebCamTexture webcamTexture;
    private TesseractDriver tesseractDriver;
    private bool isTesseractReady = false;
    private float nextOcrTime = 0f;

    void Start()
    {
        // 1. 初始化 Tesseract（内部会自动处理 Android 下的 tessdata.tgz 复制）
        tesseractDriver = new TesseractDriver();
        tesseractDriver.Setup(OnTesseractSetup);

        // 2. 启动摄像头
        StartCamera();
    }

    // --------------------- 摄像头相关 ---------------------
    void StartCamera()
    {
#if UNITY_ANDROID
        if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
        {
            Permission.RequestUserPermission(Permission.Camera);
            StartCoroutine(WaitForCameraPermission());
            return;
        }
#endif
        StartCameraInternal();
    }

#if UNITY_ANDROID
    IEnumerator WaitForCameraPermission()
    {
        while (!Permission.HasUserAuthorizedPermission(Permission.Camera))
            yield return null;
        StartCameraInternal();
    }
#endif

    void StartCameraInternal()
    {
        WebCamDevice[] devices = WebCamTexture.devices;
        if (devices.Length == 0)
        {
            Debug.LogError("未找到摄像头");
            return;
        }
        webcamTexture = new WebCamTexture(devices[0].name, requestedWidth, requestedHeight);
        if (previewImage != null)
            previewImage.texture = webcamTexture;
        webcamTexture.Play();

        // 等待第一帧后调整画面显示
        StartCoroutine(AdjustCameraDisplay());
    }

    IEnumerator AdjustCameraDisplay()
    {
        while (webcamTexture.width < 100)
            yield return null;

        // 旋转和镜像修正
        float rotation = -webcamTexture.videoRotationAngle;
        bool mirrored = webcamTexture.videoVerticallyMirrored;
        Rect uvRect = mirrored ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1);

        if (previewImage != null)
        {
            previewImage.rectTransform.localEulerAngles = new Vector3(0, 0, rotation);
            previewImage.uvRect = uvRect;

            AspectRatioFitter fitter = previewImage.GetComponent<AspectRatioFitter>();
            if (fitter == null)
                fitter = previewImage.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = (float)webcamTexture.width / webcamTexture.height;
        }
    }

    // --------------------- Tesseract 回调 ---------------------
    void OnTesseractSetup()
    {
        isTesseractReady = true;
        Debug.Log("Tesseract 已就绪，开始识别摄像头画面");
    }

    void Update()
    {
        if (!isTesseractReady || webcamTexture == null || !webcamTexture.isPlaying)
            return;

        if (Time.time >= nextOcrTime)
        {
            nextOcrTime = Time.time + ocrInterval;
            RecognizeFromCamera();
        }
    }

    // --------------------- 识别核心 ---------------------
    void RecognizeFromCamera()
    {
        // 截取当前帧
        Texture2D snapshot = new Texture2D(webcamTexture.width, webcamTexture.height, TextureFormat.RGB24, false);
        snapshot.SetPixels(webcamTexture.GetPixels());
        snapshot.Apply();

        // 预处理（二值化、放大）
        Texture2D processed = PreprocessImage(snapshot);

        // 调用 Tesseract 识别
        string rawText = tesseractDriver.Recognize(processed);
        Debug.Log($"原始识别文本: {rawText}");

        // 【调试】保存预处理后的图片到手机，便于查看二值化效果
        byte[] png = processed.EncodeToPNG();
        string debugPath = Path.Combine(Application.persistentDataPath, "debug_frame.png");
        File.WriteAllBytes(debugPath, png);
        Debug.Log($"预处理图片已保存: {debugPath}");

        // 提取算式并计算
        string expression = ExtractMathExpression(rawText);
        if (!string.IsNullOrEmpty(expression))
        {
            double? result = EvaluateExpression(expression);
            if (result.HasValue)
            {
                resultText.text = $"{expression} = {result.Value}";
                Debug.Log($"识别成功: {expression} = {result.Value}");
            }
            else
            {
                resultText.text = $"算式无效: {expression}";
            }
        }
        else
        {
            resultText.text = $"未识别到算式: {rawText}";
        }

        Destroy(snapshot);
        Destroy(processed);
    }

    // --------------------- 图像预处理 ---------------------
    Texture2D PreprocessImage(Texture2D src)
    {
        // 放大2倍（让数字更清晰）
        int newW = src.width * 2;
        int newH = src.height * 2;
        Texture2D scaled = new Texture2D(newW, newH, TextureFormat.RGB24, false);
        Color[] srcPixels = src.GetPixels();
        Color[] dstPixels = new Color[newW * newH];
        for (int y = 0; y < newH; y++)
        {
            for (int x = 0; x < newW; x++)
            {
                int srcX = x / 2;
                int srcY = y / 2;
                dstPixels[y * newW + x] = srcPixels[srcY * src.width + srcX];
            }
        }
        scaled.SetPixels(dstPixels);
        scaled.Apply();

        // 二值化（黑白）
        Color[] pixels = scaled.GetPixels();
        for (int i = 0; i < pixels.Length; i++)
        {
            float gray = pixels[i].grayscale;
            pixels[i] = gray > binarizeThreshold ? Color.white : Color.black;
        }
        scaled.SetPixels(pixels);
        scaled.Apply();

        return scaled;
    }

    // --------------------- 表达式提取与清洗 ---------------------
    string ExtractMathExpression(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        // 白名单：数字、运算符、括号、小数点、等号
        string allowedChars = "0123456789+-*/=x÷():~";
        StringBuilder sb = new StringBuilder();
        foreach (char c in raw)
        {
            if (allowedChars.Contains(c))
                sb.Append(c);
        }
        string cleaned = sb.ToString();
        if (string.IsNullOrEmpty(cleaned)) return null;

        // 去掉等号后面的部分（通常等号在末尾）
        int eqIndex = cleaned.IndexOf('=');
        if (eqIndex >= 0)
            cleaned = cleaned.Substring(0, eqIndex);

        // 统一符号：× x → * , ÷ : ~ → /
        cleaned = cleaned.Replace('x', '*')
                         .Replace('X', '*')
                         .Replace('×', '*')
                         .Replace('÷', '/')
                         .Replace('~', '/')
                         .Replace(':', '/');

        // 移除空格
        cleaned = cleaned.Replace(" ", "");

        // 补全隐式乘法：数字后紧跟括号 → 数字*括号
        cleaned = Regex.Replace(cleaned, @"(\d)(\()", "$1*$2");
        // 右括号后紧跟数字 → )*数字
        cleaned = Regex.Replace(cleaned, @"(\))(\d)", "$1*$2");

        // 简单有效性检查：开头必须是数字或左括号，结尾必须是数字或右括号
        if (cleaned.Length == 0) return null;
        char first = cleaned[0];
        char last = cleaned[cleaned.Length - 1];
        if (!(char.IsDigit(first) || first == '(') || !(char.IsDigit(last) || last == ')'))
            return null;

        Debug.Log($"清洗后表达式: {cleaned}");
        return cleaned;
    }

    // --------------------- 四则运算求值（支持括号） ---------------------
    double? EvaluateExpression(string expr)
    {
        try
        {
            expr = expr.Replace(" ", "");
            // 调度场算法：中缀转后缀（逆波兰）
            var output = new List<string>();
            var operators = new Stack<char>();

            int i = 0;
            while (i < expr.Length)
            {
                char c = expr[i];
                if (char.IsDigit(c) || c == '.')
                {
                    int start = i;
                    while (i < expr.Length && (char.IsDigit(expr[i]) || expr[i] == '.'))
                        i++;
                    output.Add(expr.Substring(start, i - start));
                    continue;
                }
                else if (c == '(')
                {
                    operators.Push(c);
                }
                else if (c == ')')
                {
                    while (operators.Count > 0 && operators.Peek() != '(')
                        output.Add(operators.Pop().ToString());
                    if (operators.Count > 0 && operators.Peek() == '(')
                        operators.Pop();
                }
                else if (IsOperator(c))
                {
                    while (operators.Count > 0 && Precedence(operators.Peek()) >= Precedence(c))
                        output.Add(operators.Pop().ToString());
                    operators.Push(c);
                }
                i++;
            }
            while (operators.Count > 0)
                output.Add(operators.Pop().ToString());

            // 计算逆波兰表达式
            var stack = new Stack<double>();
            foreach (string token in output)
            {
                if (double.TryParse(token, out double num))
                {
                    stack.Push(num);
                }
                else if (token.Length == 1 && IsOperator(token[0]))
                {
                    if (stack.Count < 2) throw new Exception("表达式格式错误");
                    double b = stack.Pop();
                    double a = stack.Pop();
                    char op = token[0];
                    double result = op switch
                    {
                        '+' => a + b,
                        '-' => a - b,
                        '*' => a * b,
                        '/' => a / b,
                        _ => throw new Exception("未知运算符")
                    };
                    stack.Push(result);
                }
            }
            return stack.Pop();
        }
        catch (Exception e)
        {
            Debug.LogError($"计算错误: {e.Message}");
            return null;
        }
    }

    bool IsOperator(char c) => c == '+' || c == '-' || c == '*' || c == '/';
    int Precedence(char op) => op == '+' || op == '-' ? 1 : (op == '*' || op == '/' ? 2 : 0);

    void OnDestroy()
    {
        if (webcamTexture != null && webcamTexture.isPlaying)
            webcamTexture.Stop();
    }

    void LogToUI(string msg)
    {
        Debug.Log(msg);
        if (debugText != null)
            debugText.text += msg + "\n";
    }
}