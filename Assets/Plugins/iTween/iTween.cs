using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Unity 6-compatible iTween animation component (Pixelplacement iTween API).
/// Supports uGUI RectTransform anchoredPosition3D, CanvasGroup/Graphic fading,
/// ignoretimeScale for pause/ending modals, and zero legacy GUIText/GUITexture dependencies.
/// </summary>
public class iTween : MonoBehaviour
{
    public enum EaseType
    {
        easeInQuad,
        easeOutQuad,
        easeInOutQuad,
        easeInCubic,
        easeOutCubic,
        easeInOutCubic,
        easeInQuart,
        easeOutQuart,
        easeInOutQuart,
        easeInQuint,
        easeOutQuint,
        easeInOutQuint,
        easeInSine,
        easeOutSine,
        easeInOutSine,
        easeInExpo,
        easeOutExpo,
        easeInOutExpo,
        easeInCirc,
        easeOutCirc,
        easeInOutCirc,
        linear,
        spring,
        easeInBounce,
        easeOutBounce,
        easeInOutBounce,
        easeInBack,
        easeOutBack,
        easeInOutBack,
        easeInElastic,
        easeOutElastic,
        easeInOutElastic,
        punch
    }

    public string id { get; private set; }
    public string type { get; private set; }
    public string tweenName { get; private set; }

    private Hashtable tweenArguments;
    private EaseType easeType = EaseType.easeOutExpo;
    private float time = 1f;
    private float delay;
    private float runningTime;
    private float percentage;
    private bool isRunning;
    private bool ignoreTimeScale;
    private bool isLocal;
    private bool reverse;
    private bool delayStarted;
    private float delayRemaining;

    private Vector3[] vector3s;
    private float[] floats;
    private Color[] colors;
    private RectTransform rectTransform;
    private CanvasGroup canvasGroup;
    private Graphic uiGraphic;
    private Renderer cachedRenderer;
    private Vector3 postUpdateOffset;

    public static Hashtable Hash(params object[] args)
    {
        var hashTable = new Hashtable(args.Length / 2);
        if (args.Length % 2 != 0)
        {
            Debug.LogError("Tween Error: Hash requires an even number of arguments!");
            return null;
        }

        for (int i = 0; i < args.Length - 1; i += 2)
        {
            hashTable.Add(args[i], args[i + 1]);
        }

        return hashTable;
    }

    public static void MoveTo(GameObject target, Hashtable args) => Launch(target, "move", false, args);
    public static void MoveFrom(GameObject target, Hashtable args) => Launch(target, "move", true, args);
    public static void ScaleTo(GameObject target, Hashtable args) => Launch(target, "scale", false, args);
    public static void ScaleFrom(GameObject target, Hashtable args) => Launch(target, "scale", true, args);
    public static void PunchScale(GameObject target, Hashtable args) => Launch(target, "punchscale", false, args);
    public static void PunchPosition(GameObject target, Hashtable args) => Launch(target, "punchposition", false, args);
    public static void ShakePosition(GameObject target, Hashtable args) => Launch(target, "shakeposition", false, args);
    public static void ValueTo(GameObject target, Hashtable args) => Launch(target, "value", false, args);
    public static void FadeTo(GameObject target, Hashtable args) => Launch(target, "fade", false, args);
    public static void FadeFrom(GameObject target, Hashtable args) => Launch(target, "fade", true, args);

    public static void Stop(GameObject target)
    {
        if (target == null) return;
        foreach (iTween tween in target.GetComponents<iTween>())
        {
            tween.Dispose();
        }
    }

    public static void Stop(GameObject target, string type)
    {
        if (target == null) return;
        foreach (iTween tween in target.GetComponents<iTween>())
        {
            if (string.Equals(tween.type, type, StringComparison.OrdinalIgnoreCase))
            {
                tween.Dispose();
            }
        }
    }

    public static void StopByName(GameObject target, string name)
    {
        if (target == null || string.IsNullOrEmpty(name)) return;
        foreach (iTween tween in target.GetComponents<iTween>())
        {
            if (string.Equals(tween.tweenName, name, StringComparison.Ordinal))
            {
                tween.Dispose();
            }
        }
    }

    private static void Launch(GameObject target, string tweenType, bool isReverse, Hashtable args)
    {
        if (target == null) return;
        args = CleanArgs(args);

        string name = args.ContainsKey("name") ? args["name"] as string : null;
        if (!string.IsNullOrEmpty(name))
        {
            StopByName(target, name);
        }
        else
        {
            Stop(target, tweenType);
        }

        iTween component = target.AddComponent<iTween>();
        component.Initialize(tweenType, isReverse, name, args);
    }

    private static Hashtable CleanArgs(Hashtable args)
    {
        if (args == null) return new Hashtable();
        var cleaned = new Hashtable(args.Count);
        foreach (DictionaryEntry entry in args)
        {
            if (entry.Key is string key)
            {
                cleaned[key.ToLowerInvariant()] = entry.Value;
            }
        }
        return cleaned;
    }

    private void Initialize(string tweenType, bool isReverse, string name, Hashtable args)
    {
        id = Guid.NewGuid().ToString("N");
        type = tweenType;
        tweenName = name;
        reverse = isReverse;
        tweenArguments = args;

        rectTransform = transform as RectTransform;
        canvasGroup = GetComponent<CanvasGroup>();
        uiGraphic = GetComponent<Graphic>();
        cachedRenderer = GetComponent<Renderer>();

        ignoreTimeScale = args.ContainsKey("ignoretimescale") && Convert.ToBoolean(args["ignoretimescale"]);
        isLocal = args.ContainsKey("islocal") && Convert.ToBoolean(args["islocal"]);
        time = args.ContainsKey("time") ? Mathf.Max(0.0001f, Convert.ToSingle(args["time"])) : 1f;
        delay = args.ContainsKey("delay") ? Mathf.Max(0f, Convert.ToSingle(args["delay"])) : 0f;

        if (args.ContainsKey("easetype"))
        {
            if (args["easetype"] is EaseType et)
            {
                easeType = et;
            }
            else if (args["easetype"] is string es && Enum.TryParse(es, true, out EaseType parsed))
            {
                easeType = parsed;
            }
        }

        GenerateTargets();

        if (delay > 0f)
        {
            delayStarted = true;
            delayRemaining = delay;
            isRunning = true;
        }
        else
        {
            delayStarted = false;
            isRunning = true;
            ApplyStartIfReverse();
        }
    }

    private void ApplyStartIfReverse()
    {
        if (reverse)
        {
            ApplyTween(0f);
        }
    }

    private void GenerateTargets()
    {
        switch (type)
        {
            case "move":
                GenerateMoveTargets();
                break;
            case "scale":
                GenerateScaleTargets();
                break;
            case "punchscale":
                vector3s = new Vector3[3];
                vector3s[0] = transform.localScale;
                vector3s[1] = GetVector3Arg("amount", Vector3.zero);
                break;
            case "punchposition":
            case "shakeposition":
                vector3s = new Vector3[3];
                vector3s[0] = GetPosition();
                vector3s[1] = GetVector3Arg("amount", Vector3.zero);
                if (vector3s[1] == Vector3.zero)
                {
                    vector3s[1] = new Vector3(
                        GetFloatArg("x", 0f),
                        GetFloatArg("y", 0f),
                        GetFloatArg("z", 0f));
                }
                postUpdateOffset = Vector3.zero;
                break;
            case "fade":
                GenerateFadeTargets();
                break;
            case "value":
                GenerateValueTargets();
                break;
        }
    }

    private void GenerateMoveTargets()
    {
        vector3s = new Vector3[2];
        Vector3 current = GetPosition();
        Vector3 target = current;

        if (tweenArguments.ContainsKey("position") && tweenArguments["position"] is Vector3 posVec)
        {
            target = posVec;
        }
        else
        {
            if (tweenArguments.ContainsKey("x")) target.x = Convert.ToSingle(tweenArguments["x"]);
            if (tweenArguments.ContainsKey("y")) target.y = Convert.ToSingle(tweenArguments["y"]);
            if (tweenArguments.ContainsKey("z")) target.z = Convert.ToSingle(tweenArguments["z"]);
        }

        if (reverse)
        {
            vector3s[0] = target;
            vector3s[1] = current;
        }
        else
        {
            vector3s[0] = current;
            vector3s[1] = target;
        }
    }

    private void GenerateScaleTargets()
    {
        vector3s = new Vector3[2];
        Vector3 current = transform.localScale;
        Vector3 target = current;

        if (tweenArguments.ContainsKey("scale") && tweenArguments["scale"] is Vector3 scaleVec)
        {
            target = scaleVec;
        }
        else
        {
            if (tweenArguments.ContainsKey("x")) target.x = Convert.ToSingle(tweenArguments["x"]);
            if (tweenArguments.ContainsKey("y")) target.y = Convert.ToSingle(tweenArguments["y"]);
            if (tweenArguments.ContainsKey("z")) target.z = Convert.ToSingle(tweenArguments["z"]);
        }

        if (reverse)
        {
            vector3s[0] = target;
            vector3s[1] = current;
        }
        else
        {
            vector3s[0] = current;
            vector3s[1] = target;
        }
    }

    private void GenerateFadeTargets()
    {
        floats = new float[2];
        float current = GetAlpha();
        float target = tweenArguments.ContainsKey("alpha")
            ? Convert.ToSingle(tweenArguments["alpha"])
            : current;

        if (reverse)
        {
            floats[0] = target;
            floats[1] = current;
        }
        else
        {
            floats[0] = current;
            floats[1] = target;
        }
    }

    private void GenerateValueTargets()
    {
        object fromVal = tweenArguments.ContainsKey("from") ? tweenArguments["from"] : 0f;
        object toVal = tweenArguments.ContainsKey("to") ? tweenArguments["to"] : 1f;

        if (fromVal is Color cFrom && toVal is Color cTo)
        {
            colors = new[] { cFrom, cTo };
        }
        else if (fromVal is Vector3 vFrom && toVal is Vector3 vTo)
        {
            vector3s = new[] { vFrom, vTo };
        }
        else
        {
            floats = new[] { Convert.ToSingle(fromVal), Convert.ToSingle(toVal) };
        }
    }

    private void Update()
    {
        if (!isRunning) return;

        float dt = ignoreTimeScale ? Time.unscaledDeltaTime : Time.deltaTime;
        dt = Mathf.Min(dt, 0.05f);

        if (delayStarted)
        {
            delayRemaining -= dt;
            if (delayRemaining > 0f) return;

            delayStarted = false;
            ApplyStartIfReverse();
        }

        runningTime += dt;
        percentage = Mathf.Clamp01(runningTime / time);
        ApplyTween(percentage);

        if (percentage >= 1f)
        {
            FinishTween();
        }
    }

    private void ApplyTween(float t)
    {
        float eased = EvaluateEase(easeType, t);

        switch (type)
        {
            case "move":
                SetPosition(Vector3.LerpUnclamped(vector3s[0], vector3s[1], eased));
                break;

            case "scale":
                transform.localScale = Vector3.LerpUnclamped(vector3s[0], vector3s[1], eased);
                break;

            case "punchscale":
                {
                    float x = Punch(vector3s[1].x, t);
                    float y = Punch(vector3s[1].y, t);
                    float z = Punch(vector3s[1].z, t);
                    transform.localScale = vector3s[0] + new Vector3(x, y, z);
                }
                break;

            case "punchposition":
                {
                    Vector3 basePos = GetPosition() - postUpdateOffset;
                    Vector3 delta = new Vector3(
                        Punch(vector3s[1].x, t),
                        Punch(vector3s[1].y, t),
                        Punch(vector3s[1].z, t));
                    postUpdateOffset = delta;
                    SetPosition(basePos + delta);
                }
                break;

            case "shakeposition":
                {
                    Vector3 basePos = GetPosition() - postUpdateOffset;
                    if (t >= 1f)
                    {
                        postUpdateOffset = Vector3.zero;
                        SetPosition(basePos);
                    }
                    else
                    {
                        float decay = 1f - t;
                        Vector3 shake = new Vector3(
                            UnityEngine.Random.Range(-vector3s[1].x, vector3s[1].x) * decay,
                            UnityEngine.Random.Range(-vector3s[1].y, vector3s[1].y) * decay,
                            UnityEngine.Random.Range(-vector3s[1].z, vector3s[1].z) * decay);
                        postUpdateOffset = shake;
                        SetPosition(basePos + shake);
                    }
                }
                break;

            case "fade":
                SetAlpha(Mathf.LerpUnclamped(floats[0], floats[1], eased));
                break;

            case "value":
                InvokeValueUpdate(eased);
                break;
        }

        if (type != "value")
        {
            InvokeCallback("onupdate", "onupdatetarget", "onupdateparams", null);
        }
    }

    private void InvokeValueUpdate(float eased)
    {
        object payload = null;
        if (floats != null)
        {
            payload = Mathf.LerpUnclamped(floats[0], floats[1], eased);
        }
        else if (colors != null)
        {
            payload = Color.LerpUnclamped(colors[0], colors[1], eased);
        }
        else if (vector3s != null)
        {
            payload = Vector3.LerpUnclamped(vector3s[0], vector3s[1], eased);
        }

        if (tweenArguments.ContainsKey("onupdate"))
        {
            object cb = tweenArguments["onupdate"];
            if (cb is Action<float> floatAction && payload is float f)
            {
                floatAction.Invoke(f);
                return;
            }
            if (cb is Action<Color> colorAction && payload is Color c)
            {
                colorAction.Invoke(c);
                return;
            }
            if (cb is Action<Vector3> vecAction && payload is Vector3 v)
            {
                vecAction.Invoke(v);
                return;
            }
        }

        InvokeCallback("onupdate", "onupdatetarget", "onupdateparams", payload);
    }

    private void FinishTween()
    {
        isRunning = false;
        InvokeCallback("oncomplete", "oncompletetarget", "oncompleteparams", null);
        Destroy(this);
    }

    private void Dispose()
    {
        if (type == "punchposition" || type == "shakeposition")
        {
            if (vector3s != null)
            {
                SetPosition(GetPosition() - postUpdateOffset);
                postUpdateOffset = Vector3.zero;
            }
        }
        else if (type == "punchscale" && vector3s != null)
        {
            transform.localScale = vector3s[0];
        }

        isRunning = false;
        Destroy(this);
    }

    private void InvokeCallback(string methodKey, string targetKey, string paramsKey, object fallbackParam)
    {
        if (!tweenArguments.ContainsKey(methodKey)) return;

        object cb = tweenArguments[methodKey];
        if (cb is Action action)
        {
            action.Invoke();
            return;
        }

        if (cb is string methodName && !string.IsNullOrEmpty(methodName))
        {
            GameObject target = tweenArguments.ContainsKey(targetKey)
                ? tweenArguments[targetKey] as GameObject
                : gameObject;
            if (target == null) return;

            object param = tweenArguments.ContainsKey(paramsKey) ? tweenArguments[paramsKey] : fallbackParam;
            if (param != null)
            {
                target.SendMessage(methodName, param, SendMessageOptions.DontRequireReceiver);
            }
            else
            {
                target.SendMessage(methodName, SendMessageOptions.DontRequireReceiver);
            }
        }
    }

    private Vector3 GetPosition()
    {
        if (isLocal)
        {
            return rectTransform != null ? rectTransform.anchoredPosition3D : transform.localPosition;
        }
        return transform.position;
    }

    private void SetPosition(Vector3 value)
    {
        if (isLocal)
        {
            if (rectTransform != null)
            {
                rectTransform.anchoredPosition3D = value;
            }
            else
            {
                transform.localPosition = value;
            }
        }
        else
        {
            transform.position = value;
        }
    }

    private float GetAlpha()
    {
        if (canvasGroup != null) return canvasGroup.alpha;
        if (uiGraphic != null) return uiGraphic.color.a;
        if (cachedRenderer != null && cachedRenderer.material != null && cachedRenderer.material.HasProperty("_Color"))
        {
            return cachedRenderer.material.color.a;
        }
        return 1f;
    }

    private void SetAlpha(float alpha)
    {
        alpha = Mathf.Clamp01(alpha);
        if (canvasGroup != null)
        {
            canvasGroup.alpha = alpha;
            return;
        }
        if (uiGraphic != null)
        {
            Color c = uiGraphic.color;
            c.a = alpha;
            uiGraphic.color = c;
            return;
        }
        if (cachedRenderer != null && cachedRenderer.material != null && cachedRenderer.material.HasProperty("_Color"))
        {
            Color c = cachedRenderer.material.color;
            c.a = alpha;
            cachedRenderer.material.color = c;
        }
    }

    private Vector3 GetVector3Arg(string key, Vector3 defaultValue)
    {
        return tweenArguments.ContainsKey(key) && tweenArguments[key] is Vector3 v ? v : defaultValue;
    }

    private float GetFloatArg(string key, float defaultValue)
    {
        return tweenArguments.ContainsKey(key) ? Convert.ToSingle(tweenArguments[key]) : defaultValue;
    }

    private static float Punch(float amplitude, float t)
    {
        if (Mathf.Approximately(amplitude, 0f) || t <= 0f || t >= 1f) return 0f;
        const float period = 0.3f;
        float s = period / (2f * Mathf.PI) * Mathf.Asin(0f);
        return amplitude * Mathf.Pow(2f, -10f * t) * Mathf.Sin((t - s) * (2f * Mathf.PI) / period);
    }

    private static float EvaluateEase(EaseType ease, float value)
    {
        value = Mathf.Clamp01(value);
        switch (ease)
        {
            case EaseType.linear:
                return value;
            case EaseType.easeInQuad:
                return value * value;
            case EaseType.easeOutQuad:
                return -value * (value - 2f);
            case EaseType.easeInOutQuad:
                value *= 2f;
                return value < 1f ? 0.5f * value * value : -0.5f * ((value - 1f) * (value - 3f) - 1f);
            case EaseType.easeInCubic:
                return value * value * value;
            case EaseType.easeOutCubic:
                value -= 1f;
                return value * value * value + 1f;
            case EaseType.easeInOutCubic:
                value *= 2f;
                if (value < 1f) return 0.5f * value * value * value;
                value -= 2f;
                return 0.5f * (value * value * value + 2f);
            case EaseType.easeInQuart:
                return value * value * value * value;
            case EaseType.easeOutQuart:
                value -= 1f;
                return -(value * value * value * value - 1f);
            case EaseType.easeInOutQuart:
                value *= 2f;
                if (value < 1f) return 0.5f * value * value * value * value;
                value -= 2f;
                return -0.5f * (value * value * value * value - 2f);
            case EaseType.easeInQuint:
                return value * value * value * value * value;
            case EaseType.easeOutQuint:
                value -= 1f;
                return value * value * value * value * value + 1f;
            case EaseType.easeInOutQuint:
                value *= 2f;
                if (value < 1f) return 0.5f * value * value * value * value * value;
                value -= 2f;
                return 0.5f * (value * value * value * value * value + 2f);
            case EaseType.easeInSine:
                return -Mathf.Cos(value * (Mathf.PI * 0.5f)) + 1f;
            case EaseType.easeOutSine:
                return Mathf.Sin(value * (Mathf.PI * 0.5f));
            case EaseType.easeInOutSine:
                return -0.5f * (Mathf.Cos(Mathf.PI * value) - 1f);
            case EaseType.easeInExpo:
                return value == 0f ? 0f : Mathf.Pow(2f, 10f * (value - 1f));
            case EaseType.easeOutExpo:
                return Mathf.Approximately(value, 1f) ? 1f : -Mathf.Pow(2f, -10f * value) + 1f;
            case EaseType.easeInOutExpo:
                if (value == 0f) return 0f;
                if (Mathf.Approximately(value, 1f)) return 1f;
                value *= 2f;
                return value < 1f
                    ? 0.5f * Mathf.Pow(2f, 10f * (value - 1f))
                    : 0.5f * (-Mathf.Pow(2f, -10f * (value - 1f)) + 2f);
            case EaseType.easeInCirc:
                return -(Mathf.Sqrt(1f - value * value) - 1f);
            case EaseType.easeOutCirc:
                value -= 1f;
                return Mathf.Sqrt(1f - value * value);
            case EaseType.easeInOutCirc:
                value *= 2f;
                if (value < 1f) return -0.5f * (Mathf.Sqrt(1f - value * value) - 1f);
                value -= 2f;
                return 0.5f * (Mathf.Sqrt(1f - value * value) + 1f);
            case EaseType.spring:
                value = Mathf.Clamp01(value);
                value = (Mathf.Sin(value * Mathf.PI * (0.2f + 2.5f * value * value * value)) * Mathf.Pow(1f - value, 2.2f) + value) * (1f + (1.2f * (1f - value)));
                return value;
            case EaseType.easeInBack:
                {
                    const float s = 1.70158f;
                    return value * value * ((s + 1f) * value - s);
                }
            case EaseType.easeOutBack:
                {
                    const float s = 1.70158f;
                    value -= 1f;
                    return value * value * ((s + 1f) * value + s) + 1f;
                }
            case EaseType.easeInOutBack:
                {
                    float s = 1.70158f * 1.525f;
                    value *= 2f;
                    if (value < 1f) return 0.5f * (value * value * ((s + 1f) * value - s));
                    value -= 2f;
                    return 0.5f * (value * value * ((s + 1f) * value + s) + 2f);
                }
            case EaseType.easeOutBounce:
                return EaseOutBounce(value);
            case EaseType.easeInBounce:
                return 1f - EaseOutBounce(1f - value);
            case EaseType.easeInOutBounce:
                return value < 0.5f
                    ? (1f - EaseOutBounce(1f - value * 2f)) * 0.5f
                    : EaseOutBounce(value * 2f - 1f) * 0.5f + 0.5f;
            case EaseType.easeOutElastic:
                if (value == 0f) return 0f;
                if (Mathf.Approximately(value, 1f)) return 1f;
                return Mathf.Pow(2f, -10f * value) * Mathf.Sin((value - 0.075f) * (2f * Mathf.PI) / 0.3f) + 1f;
            case EaseType.easeInElastic:
                if (value == 0f) return 0f;
                if (Mathf.Approximately(value, 1f)) return 1f;
                value -= 1f;
                return -(Mathf.Pow(2f, 10f * value) * Mathf.Sin((value - 0.075f) * (2f * Mathf.PI) / 0.3f));
            case EaseType.easeInOutElastic:
                if (value == 0f) return 0f;
                if (Mathf.Approximately(value, 1f)) return 1f;
                value *= 2f;
                if (value < 1f)
                {
                    return -0.5f * (Mathf.Pow(2f, 10f * (value - 1f)) * Mathf.Sin((value - 1f - 0.1125f) * (2f * Mathf.PI) / 0.45f));
                }
                return 0.5f * Mathf.Pow(2f, -10f * (value - 1f)) * Mathf.Sin((value - 1f - 0.1125f) * (2f * Mathf.PI) / 0.45f) + 1f;
            default:
                return value;
        }
    }

    private static float EaseOutBounce(float d)
    {
        if (d < 1f / 2.75f) return 7.5625f * d * d;
        if (d < 2f / 2.75f) { d -= 1.5f / 2.75f; return 7.5625f * d * d + 0.75f; }
        if (d < 2.5f / 2.75f) { d -= 2.25f / 2.75f; return 7.5625f * d * d + 0.9375f; }
        d -= 2.625f / 2.75f;
        return 7.5625f * d * d + 0.984375f;
    }
}
