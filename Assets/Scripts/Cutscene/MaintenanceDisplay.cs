using GameDevelopmentProject.UI;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace GameDevelopmentProject.Cutscene
{
    // Temporary, non-interactive surfaces. They never participate in physics or inventory.
    internal sealed class MaintenanceDisplay
    {
        private GameObject surface;
        private Canvas overlay;
        private CanvasGroup dimmer;
        private TextMeshProUGUI status;
        private Image indicator;
        private RectTransform sheet;
        private int openedFrame;

        internal bool IsMounted => surface != null && sheet != null;

        internal static Vector3 NotePoint(Transform marker, Vector3 facing)
        {
            // The note belongs on the wall below the housing, not on the raised card reader.
            Vector3 center = marker.TryGetComponent(out Collider box) ? box.bounds.center : marker.position;
            var housing = marker.parent.GetComponentInChildren<MeshRenderer>();
            if (housing != null)
            {
                center = housing.bounds.center;
                center.y = housing.bounds.min.y - 0.057f;
            }
            Vector3 origin = center - facing * 0.30f;
            float nearest = 0.55f;
            foreach (var hit in Physics.RaycastAll(origin, facing, nearest, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.distance >= nearest || hit.collider.transform.IsChildOf(marker.parent) ||
                    hit.collider.attachedRigidbody != null || Vector3.Dot(hit.normal, -facing) < 0.95f) continue;
                nearest = hit.distance;
                center = hit.point;
            }
            return center - facing * 0.002f;
        }

        internal void AttachTo(Transform scanner)
        {
            surface.name = "Scanner Maintenance Note";
            surface.transform.SetParent(scanner, true);
        }

        // The interaction collider is at floor level. Both the shot and the permanent display
        // use the front of the same rack unit, facing local -X.
        internal static Vector3 LinkPoint(Transform server)
        {
            Vector3 facing = Vector3.ProjectOnPlane(server.right, Vector3.up).normalized;
            foreach (var mesh in server.GetComponentsInChildren<MeshRenderer>())
            {
                if (mesh.name != "1u_server9") continue;
                Bounds bounds = mesh.bounds;
                float depth = Mathf.Abs(facing.x) * bounds.extents.x + Mathf.Abs(facing.z) * bounds.extents.z;
                return bounds.center - facing * (depth + 0.012f);
            }
            return server.position + Vector3.up * 1.34f - facing * 0.35f;
        }

        internal void MountLink(Transform server)
        {
            if (IsMounted) return;
            Vector3 facing = Vector3.ProjectOnPlane(server.right, Vector3.up).normalized;
            if (facing.sqrMagnitude < 0.001f) return;
            Mount(LinkPoint(server), facing, false);
            surface.name = "Server Link Status";
            surface.transform.SetParent(server, true);
        }

        internal void Mount(Vector3 point, Vector3 forward, bool scanner)
        {
            surface = new GameObject("Maintenance Display", typeof(RectTransform), typeof(Canvas));
            surface.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)surface.transform;
            rect.SetPositionAndRotation(point, Quaternion.LookRotation(forward));
            rect.sizeDelta = new Vector2(840f, scanner ? 480f : 190f);
            rect.localScale = Vector3.one * (scanner ? 0.00019f : 0.00032f);
            sheet = CherzoUiTheme.CreateImage(rect, "Service Panel",
                scanner ? CherzoUiTheme.PaperNote : CherzoUiTheme.Obsidian).rectTransform;
            CherzoUiTheme.StretchFull(sheet);
            if (!scanner)
            {
                status = CherzoUiTheme.CreateText(sheet, "Link", "LINK    /    OFFLINE",
                    CherzoUiTheme.Sans, 64f, CherzoUiTheme.Tungsten, TextAlignmentOptions.Center);
                CherzoUiTheme.AnchorTopStretch(status.rectTransform, 0f, 190f, 0f, 140f);
                indicator = CherzoUiTheme.CreateImage(sheet, "Link Button", CherzoUiTheme.Tungsten);
                CherzoUiTheme.AnchorTopStretch(indicator.rectTransform, 27f, 136f, 700f, 10f);
                return;
            }

            // Keep the mounting strip on the world canvas when the page opens for reading.
            var tape = CherzoUiTheme.CreateImage(rect, "Mounting Strip", new Color(0.68f, 0.59f, 0.39f, 0.88f));
            CherzoUiTheme.AnchorTopStretch(tape.rectTransform, -24f, 48f, 294f, 294f);
            Line("Department", "FACILITY ENGINEERING     /     ACCESS CONTROL", 38f, 38f, 22f);
            var rule = CherzoUiTheme.CreateImage(sheet, "Rule", CherzoUiTheme.PaperDivider);
            CherzoUiTheme.AnchorTopStretch(rule.rectTransform, 88f, 2f, 56f, 56f);
            Line("Title", "Scanner maintenance", 105f, 72f, 46f);
            Line("Diagnosis", "The scanner fuse has failed. Power is offline.", 192f, 48f, 28f);
            Line("Instructions", "Retrieve an External Fuse from the utility area.\nHold it and install it on the scanner panel.\nThen scan your ID Card again.", 250f, 147f, 28f);
            Line("Footer", "SERVICE NOTE     /     LOBBY", 408f, 36f, 21f);
        }

        private void Line(string name, string text, float top, float height, float size)
        {
            var label = CherzoUiTheme.CreateText(sheet, name, text, CherzoUiTheme.Sans, size,
                size < 26f ? CherzoUiTheme.PaperMutedInk : CherzoUiTheme.PaperInk);
            CherzoUiTheme.AnchorTopStretch(label.rectTransform, top, height, 56f, 56f);
        }

        internal void SetConnected()
        {
            if (status == null) return;
            status.text = "LINK    /    ONLINE";
            status.color = CherzoUiTheme.Verified;
            if (indicator != null) indicator.color = status.color;
        }

        internal bool Reading()
        {
            if (sheet == null) return false;
            if (overlay == null)
            {
                overlay = CherzoUiTheme.CreateOverlayCanvas("Maintenance Note", 300, false);
                overlay.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                dimmer = overlay.gameObject.AddComponent<CanvasGroup>();
                var scrim = CherzoUiTheme.CreateImage(overlay.transform, "Scrim", CherzoUiTheme.Scrim);
                CherzoUiTheme.StretchFull(scrim.rectTransform);
                sheet.SetParent(overlay.transform, false);
                sheet.anchorMin = sheet.anchorMax = Vector2.one * 0.5f;
                sheet.anchoredPosition = Vector2.zero;
                sheet.sizeDelta = new Vector2(840f, 480f);
                var hint = CherzoUiTheme.CreateText(overlay.transform, "Dismiss", "[ E ]   Close note",
                    CherzoUiTheme.Sans, 26f, CherzoUiTheme.PrimaryText, TextAlignmentOptions.Center);
                hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = Vector2.one * 0.5f;
                hint.rectTransform.sizeDelta = new Vector2(600f, 60f);
                hint.rectTransform.anchoredPosition = Vector2.down * 294f;
                openedFrame = Time.frameCount;
                dimmer.alpha = 0f;
            }
            dimmer.alpha = Mathf.MoveTowards(dimmer.alpha, 1f, Time.unscaledDeltaTime * 6f);
            var keys = Keyboard.current;
            bool close = keys != null && (keys.eKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame ||
                keys.escapeKey.wasPressedThisFrame);
            close |= Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
            if (Time.frameCount == openedFrame || !close) return true;
            CloseReader();
            return false;
        }

        internal void CloseReader()
        {
            if (overlay == null) return;
            if (IsMounted)
            {
                sheet.SetParent(surface.transform, false);
                CherzoUiTheme.StretchFull(sheet);
                sheet.SetAsFirstSibling();
            }
            overlay.gameObject.SetActive(false);
            Object.Destroy(overlay.gameObject);
            overlay = null;
        }

        internal void Clear()
        {
            if (overlay != null) Object.Destroy(overlay.gameObject);
            if (surface != null) Object.Destroy(surface);
        }
    }
}
