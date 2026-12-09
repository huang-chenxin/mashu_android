using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Text.RegularExpressions;
using System.Linq;

#if UNITY_ANDROID
using UnityEngine.Android;
#endif

public class CameraTest : MonoBehaviour
{
    [Header("百度云账号信息")]
    public string apiKey = "你的API Key";
    public string secretKey = "你的Secret Key";

    [Header("摄像头设置")]
    public int fallbackWidth = 1280;
    public int fallbackHeight = 720;
    public RawImage previewImage;

    [Header("UI组件")]
    public Button captureButton;
    public Text resultText;
    public Text debugText;
    public Slider zoomSlider;

    [Header("连拍设置")]
    public int captureCount = 5;                // 检测到题目后的连拍张数
    public int maxConcurrentRequests = 2;        // 第二阶段并发 OCR 数

    [Header("TCP通信")]
    public TCPClientManager tcpManager;

    [Header("语音播报")]
    public AndroidTTS androidTTS;

    private WebCamTexture webcamTexture;
    private string accessToken = "";
    private const string TokenUrl = "https://aip.baidubce.com/oauth/2.0/token";
    private const string OcrUrl = "https://aip.baidubce.com/rest/2.0/ocr/v1/general_basic";

    private float currentZoom = 1f;
    private const float MinZoom = 1f;
    private const float MaxZoom = 4f;

    // 存储单次识别结果
    private class OcrResult
    {
        public string rawText;
        public string expression;
        public double? resultValue;
        public string finalMod;   // 模 4 后的字符串
    }

    void Start()
    {
        StartCoroutine(InitCamera());
        StartCoroutine(GetAccessToken());

        if (captureButton != null)
            captureButton.onClick.AddListener(OnCaptureButtonClick);
        else
            Debug.LogError("请将拍照按钮拖拽到 captureButton 字段");

        if (zoomSlider != null)
        {
            zoomSlider.minValue = MinZoom;
            zoomSlider.maxValue = MaxZoom;
            zoomSlider.value = currentZoom;
            zoomSlider.onValueChanged.AddListener(OnZoomChanged);
        }
    }

    IEnumerator InitCamera()
    {
#if UNITY_ANDROID
        if (!Permission.HasUserAuthorizedPermission(Permission.Camera))
        {
            Permission.RequestUserPermission(Permission.Camera);
            while (!Permission.HasUserAuthorizedPermission(Permission.Camera))
                yield return null;
        }
#endif
        WebCamDevice[] devices = WebCamTexture.devices;
        if (devices.Length == 0)
        {
            LogDebug("未找到摄像头设备", true);
            yield break;
        }

        WebCamDevice device = devices[0];
        webcamTexture = new WebCamTexture(device.name, fallbackWidth, fallbackHeight, 30);
        previewImage.texture = webcamTexture;
        webcamTexture.Play();

        while (webcamTexture.width < 100)
            yield return null;

        LogDebug($"摄像头已启动: {webcamTexture.width}x{webcamTexture.height}");
    }

    IEnumerator GetAccessToken()
    {
        if (string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(secretKey))
        {
            LogDebug("请填写百度 API Key 和 Secret Key", true);
            yield break;
        }
        string url = $"{TokenUrl}?grant_type=client_credentials&client_id={apiKey}&client_secret={secretKey}";
        using (UnityWebRequest req = UnityWebRequest.Get(url))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success)
            {
                LogDebug($"获取 Token 失败: {req.error}", true);
                yield break;
            }
            var resp = JsonUtility.FromJson<TokenResponse>(req.downloadHandler.text);
            accessToken = resp.access_token;
            LogDebug($"Access Token 获取成功");
        }
    }

    // ==================== 缩放控制 ====================
    void OnZoomChanged(float value)
    {
        currentZoom = value;
        UpdatePreviewZoom();
    }

    void UpdatePreviewZoom()
    {
        if (previewImage == null) return;
        float halfZoom = 1.0f / currentZoom;
        Rect uvRect = new Rect(
            0.5f - halfZoom / 2f,
            0.5f - halfZoom / 2f,
            halfZoom,
            halfZoom
        );
        previewImage.uvRect = uvRect;
    }

    // ==================== 按钮触发：等待题目 → 连拍投票 ====================
    void OnCaptureButtonClick()
    {
        if (webcamTexture == null || !webcamTexture.isPlaying)
        {
            LogDebug("摄像头未就绪", true);
            return;
        }
        if (string.IsNullOrEmpty(accessToken))
        {
            LogDebug("请等待 Access Token 获取完成", true);
            return;
        }

        StartCoroutine(CaptureUntilValidAndVote());
    }

    /// <summary>
    /// 第一阶段：循环检测画面，直到识别出算式
    /// 第二阶段：连拍指定张数并投票
    /// </summary>
    IEnumerator CaptureUntilValidAndVote()
    {
        if (captureButton != null)
            captureButton.interactable = false;

        // ---------- 第一阶段：等待有效算式出现 ----------
        OcrResult firstValid = null;
        float waitTimeout = 20f;            // 最多等待20秒
        float startTime = Time.time;

        LogDebug("等待题目出现...");

        while (firstValid == null && (Time.time - startTime) < waitTimeout)
        {
            // 等待帧结束，获取当前摄像头画面
            yield return new WaitForEndOfFrame();

            Texture2D snapshot = new Texture2D(webcamTexture.width, webcamTexture.height, TextureFormat.RGB24, false);
            snapshot.SetPixels(webcamTexture.GetPixels());
            snapshot.Apply();

            // 单次识别（利用已有的 ProcessSingleImage 方法，通过临时数组接收结果）
            OcrResult[] tempResults = new OcrResult[1];
            bool complete = false;
            StartCoroutine(ProcessSingleImage(snapshot, 0, tempResults, () => complete = true));

            // 等待识别完成
            while (!complete) yield return null;

            OcrResult res = tempResults[0];
            if (res != null && !string.IsNullOrEmpty(res.finalMod))
            {
                firstValid = res;
                LogDebug($"检测到算式: {firstValid.expression} = {firstValid.resultValue}");
            }
            else
            {
                // 避免请求过快，短暂等待后再试
                yield return new WaitForSeconds(0.3f);
            }
        }

        if (firstValid == null)
        {
            LogDebug("等待超时，未检测到算式", true);
            if (captureButton != null) captureButton.interactable = true;
            yield break;
        }

        // ---------- 第二阶段：连拍并投票 ----------
        LogDebug("题目已出现，开始连拍...");
        List<Texture2D> snapshots = new List<Texture2D>();

        for (int i = 0; i < captureCount; i++)
        {
            yield return new WaitForEndOfFrame();

            Texture2D snap = new Texture2D(webcamTexture.width, webcamTexture.height, TextureFormat.RGB24, false);
            snap.SetPixels(webcamTexture.GetPixels());
            snap.Apply();
            snapshots.Add(snap);

            LogDebug($"连拍第 {i + 1}/{captureCount} 张");
        }

        // 批量并发识别
        yield return StartCoroutine(ProcessBatch(snapshots));

        // 清理
        foreach (var tex in snapshots)
            Destroy(tex);

        if (captureButton != null)
            captureButton.interactable = true;
    }

    /// <summary>
    /// 并发批量处理图像（原 ProcessBatch 保持一致）
    /// </summary>
    IEnumerator ProcessBatch(List<Texture2D> images)
    {
        OcrResult[] results = new OcrResult[images.Count];
        int completedCount = 0;
        int nextIndex = 0;
        int running = 0;

        while (completedCount < images.Count)
        {
            while (running < maxConcurrentRequests && nextIndex < images.Count)
            {
                int idx = nextIndex++;
                running++;
                StartCoroutine(ProcessSingleImage(images[idx], idx, results, () =>
                {
                    completedCount++;
                    running--;
                }));
            }
            yield return null;
        }

        FinalizeResults(results);
    }

    /// <summary>
    /// 处理单张图片：缩放 → 编码 → 发送 OCR → 解析 → 回调
    /// </summary>
    IEnumerator ProcessSingleImage(Texture2D original, int index, OcrResult[] results, Action onComplete)
    {
        int maxSize = 1024;
        Texture2D scaledImage = original;
        if (original.width > maxSize || original.height > maxSize)
        {
            float aspect = (float)original.width / original.height;
            int newWidth, newHeight;
            if (original.width >= original.height)
            {
                newWidth = maxSize;
                newHeight = Mathf.RoundToInt(maxSize / aspect);
            }
            else
            {
                newHeight = maxSize;
                newWidth = Mathf.RoundToInt(maxSize * aspect);
            }
            scaledImage = ScaleTexture(original, newWidth, newHeight);
            Destroy(original);
        }

        byte[] imageBytes = scaledImage.EncodeToJPG(75);
        Destroy(scaledImage);

        string base64 = Convert.ToBase64String(imageBytes);
        string url = $"{OcrUrl}?access_token={accessToken}";
        WWWForm form = new WWWForm();
        form.AddField("image", base64);

        OcrResult result = new OcrResult();
        using (UnityWebRequest req = UnityWebRequest.Post(url, form))
        {
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                LogDebug($"OCR 请求失败 (第{index + 1}张): {req.error}", true);
                results[index] = result;
                onComplete?.Invoke();
                yield break;
            }

            string responseText = req.downloadHandler.text;
            try
            {
                OcrResponse ocrResp = JsonUtility.FromJson<OcrResponse>(responseText);
                if (ocrResp != null && ocrResp.words_result != null && ocrResp.words_result.Length > 0)
                {
                    string fullText = "";
                    foreach (var item in ocrResp.words_result)
                        fullText += item.words + " ";
                    fullText = fullText.Trim();

                    result.rawText = fullText;
                    string expression = ExtractMathExpression(fullText);
                    if (!string.IsNullOrEmpty(expression))
                    {
                        double? evalResult = EvaluateExpression(expression);
                        if (evalResult.HasValue)
                        {
                            result.expression = expression;
                            result.resultValue = evalResult;
                            int modValue = (int)evalResult.Value % 4;
                            result.finalMod = modValue.ToString();
                        }
                    }
                }
                else if (ocrResp != null && !string.IsNullOrEmpty(ocrResp.error_msg))
                {
                    LogDebug($"百度错误 (第{index + 1}张): {ocrResp.error_msg} (code:{ocrResp.error_code})", true);
                }
            }
            catch (Exception e)
            {
                LogDebug($"解析响应失败 (第{index + 1}张): {e.Message}", true);
            }
        }

        results[index] = result;
        onComplete?.Invoke();
    }

    /// <summary>
    /// 多数投票，输出最终结果
    /// </summary>
    void FinalizeResults(OcrResult[] results)
    {
        var validResults = results.Where(r => r != null && !string.IsNullOrEmpty(r.finalMod)).ToList();

        if (validResults.Count == 0)
        {
            LogDebug("所有图片均未识别到有效算式", true);
            if (resultText != null) resultText.text = "未识别到算式";
            return;
        }

        var groups = validResults.GroupBy(r => r.finalMod)
                                 .OrderByDescending(g => g.Count())
                                 .ThenBy(g => g.Key);

        var bestGroup = groups.First();
        string bestMod = bestGroup.Key;
        int bestCount = bestGroup.Count();

        var sample = bestGroup.First();
        string expression = sample.expression ?? "?";
        double originalValue = sample.resultValue ?? 0;

        if (resultText != null)
            resultText.text = $"{expression} = {originalValue} (模4 = {bestMod})，投票 {bestCount}/{validResults.Count}";

        LogDebug($"最终结果: {expression}={originalValue}, 模4={bestMod}, 得票 {bestCount}/{validResults.Count}");

        if (tcpManager != null)
            tcpManager.SendData(bestMod);

        if (androidTTS != null)
            androidTTS.Speak($"计算结果是 {bestMod}");
    }

    // ==================== 辅助函数（缩放、算式提取、计算） ====================
    Texture2D ScaleTexture(Texture2D source, int targetWidth, int targetHeight)
    {
        RenderTexture rt = RenderTexture.GetTemporary(targetWidth, targetHeight);
        Graphics.Blit(source, rt);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;

        Texture2D result = new Texture2D(targetWidth, targetHeight, TextureFormat.RGB24, false);
        result.ReadPixels(new Rect(0, 0, targetWidth, targetHeight), 0, 0);
        result.Apply();

        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        return result;
    }

    string ExtractMathExpression(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        string cleaned = raw.Replace("三", "=").Replace("二", "=")
                            .Replace("一", "-").Replace("十", "+");
        cleaned = cleaned.Replace('x', '*').Replace('X', '*').Replace('×', '*')
                         .Replace('÷', '/').Replace('~', '/').Replace(':', '/');

        string pattern = @"[0-9+\-*/=().]+";
        MatchCollection matches = Regex.Matches(cleaned, pattern);

        if (matches.Count == 0) return null;

        string bestCandidate = null;
        int bestScore = -1;

        foreach (Match match in matches)
        {
            string candidate = match.Value;
            if (candidate.Length < 2) continue;

            bool hasOperator = candidate.Contains('+') || candidate.Contains('-') ||
                               candidate.Contains('*') || candidate.Contains('/') ||
                               candidate.Contains('=');
            if (!hasOperator) continue;

            int eqIdx = candidate.IndexOf('=');
            string exprPart = eqIdx >= 0 ? candidate.Substring(0, eqIdx) : candidate;
            exprPart = exprPart.Trim('*', '/', '+', '-');

            if (string.IsNullOrEmpty(exprPart) || exprPart.Length > 50) continue;

            int score = exprPart.Length;
            if (eqIdx >= 0) score += 10;

            int opCount = 0;
            foreach (char c in exprPart)
                if ("+-*/".Contains(c)) opCount++;
            if (opCount >= 1) score += opCount * 2;

            if (score > bestScore)
            {
                bestScore = score;
                bestCandidate = exprPart;
            }
        }

        if (!string.IsNullOrEmpty(bestCandidate))
        {
            int open = 0;
            foreach (char c in bestCandidate)
            {
                if (c == '(') open++;
                else if (c == ')') open--;
                if (open < 0) return null;
            }
            if (open != 0) return null;

            char first = bestCandidate[0];
            char last = bestCandidate[bestCandidate.Length - 1];
            if (!(char.IsDigit(first) || first == '(')) return null;
            if (!(char.IsDigit(last) || last == ')')) return null;

            for (int i = 0; i < bestCandidate.Length - 1; i++)
            {
                if ("+-*/".Contains(bestCandidate[i]) && "+-*/".Contains(bestCandidate[i + 1]))
                    return null;
            }

            return bestCandidate;
        }

        return null;
    }

    bool IsOperator(char c) => c == '+' || c == '-' || c == '*' || c == '/';
    int Precedence(char op) => op == '+' || op == '-' ? 1 : (op == '*' || op == '/' ? 2 : 0);

    double? EvaluateExpression(string expr)
    {
        try
        {
            expr = expr.Replace(" ", "");
            var output = new List<string>();
            var operators = new Stack<char>();
            int i = 0;
            while (i < expr.Length)
            {
                char c = expr[i];
                if (char.IsDigit(c) || c == '.')
                {
                    int start = i;
                    while (i < expr.Length && (char.IsDigit(expr[i]) || expr[i] == '.')) i++;
                    output.Add(expr.Substring(start, i - start));
                    continue;
                }
                else if (c == '(') operators.Push(c);
                else if (c == ')')
                {
                    while (operators.Count > 0 && operators.Peek() != '(')
                        output.Add(operators.Pop().ToString());
                    if (operators.Count > 0 && operators.Peek() == '(') operators.Pop();
                }
                else if (IsOperator(c))
                {
                    while (operators.Count > 0 && Precedence(operators.Peek()) >= Precedence(c))
                        output.Add(operators.Pop().ToString());
                    operators.Push(c);
                }
                i++;
            }
            while (operators.Count > 0) output.Add(operators.Pop().ToString());

            var stack = new Stack<double>();
            foreach (string token in output)
            {
                if (double.TryParse(token, out double num)) stack.Push(num);
                else if (token.Length == 1 && IsOperator(token[0]))
                {
                    double b = stack.Pop(), a = stack.Pop();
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

    void LogDebug(string msg, bool isError = false)
    {
        Debug.Log(msg);
        if (debugText != null)
            debugText.text += msg + "\n";
        if (isError && resultText != null)
            resultText.text = $"错误: {msg}";
    }

    [Serializable] class TokenResponse { public string access_token; }
    [Serializable] class OcrResponse { public WordsResult[] words_result; public int error_code; public string error_msg; }
    [Serializable] class WordsResult { public string words; }
}