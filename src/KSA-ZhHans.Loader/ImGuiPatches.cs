using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Brutal.ImGuiApi;
using HarmonyLib;

namespace KSAZhHans.Loader
{
    internal static class ImGuiPatches
    {
        internal readonly record struct ArgSpec(byte Index, bool IsWidget, bool IsCalcTextSize = false);

        private sealed class PatchSpec
        {
            public ArgSpec[] Args = Array.Empty<ArgSpec>();
            public bool PinModalViewport;
            public bool AdjustGaugeFlags;
        }

        [ThreadStatic]
        internal static bool SuppressGaugeCanvasMouseInputs;

        private static readonly ConcurrentDictionary<MethodBase, PatchSpec> _patchSpecs = new();

        private static readonly MethodInfo _translateDisplayMethod =
            typeof(UiTranslator).GetMethod(nameof(UiTranslator.TranslateDisplay), BindingFlags.Public | BindingFlags.Static)!;

        private static readonly MethodInfo _translateWidgetMethod =
            typeof(UiTranslator).GetMethod(nameof(UiTranslator.TranslateWidget), BindingFlags.Public | BindingFlags.Static)!;

        private static readonly MethodInfo _translateCalcTextSizeMethod =
            typeof(UiTranslator).GetMethod(nameof(UiTranslator.TranslateCalcTextSize), BindingFlags.Public | BindingFlags.Static)!;

        private static readonly MethodInfo _pinModalToMainViewportMethod =
            typeof(ImGuiPatches).GetMethod(nameof(PinModalToMainViewport), BindingFlags.Public | BindingFlags.Static)!;

        private static readonly MethodInfo _adjustGaugeWindowFlagsMethod =
            typeof(ImGuiPatches).GetMethod(nameof(AdjustGaugeWindowFlags), BindingFlags.Public | BindingFlags.Static)!;

        private static readonly MethodInfo _transpilerMethod =
            typeof(ImGuiPatches).GetMethod(nameof(TranspileImStringArgs), BindingFlags.NonPublic | BindingFlags.Static)!;

        public static void PinModalToMainViewport()
        {
            ImGuiViewportPtr mainViewport = ImGui.GetMainViewport();
            if (!mainViewport.IsNull())
            {
                ImGui.SetNextWindowViewport(mainViewport.ID);
            }
        }

        public static void AdjustGaugeWindowFlags(ref ImGuiWindowFlags flags)
        {
            if (SuppressGaugeCanvasMouseInputs)
            {
                flags |= ImGuiWindowFlags.NoMouseInputs;
            }
        }

        private static readonly HashSet<string> WidgetArg0Methods = new(StringComparer.Ordinal)
        {
            "Begin",
            "BeginMenu",
            "MenuItem",
            "Button",
            "SmallButton",
            "Checkbox",
            "CheckboxFlags",
            "RadioButton",
            "TextLink",
            "TextLinkOpenURL",
            "BeginCombo",
            "DragFloat",
            "DragFloat2",
            "DragFloat3",
            "DragFloat4",
            "DragFloatRange2",
            "DragInt",
            "DragInt2",
            "DragInt3",
            "DragInt4",
            "DragIntRange2",
            "DragScalar",
            "DragScalarN",
            "SliderFloat",
            "SliderFloat2",
            "SliderFloat3",
            "SliderFloat4",
            "SliderAngle",
            "SliderInt",
            "SliderInt2",
            "SliderInt3",
            "SliderInt4",
            "SliderScalar",
            "SliderScalarN",
            "VSliderFloat",
            "VSliderInt",
            "VSliderScalar",
            "InputText",
            "InputTextMultiline",
            "InputTextWithHint",
            "InputFloat",
            "InputFloat2",
            "InputFloat3",
            "InputFloat4",
            "InputInt",
            "InputInt2",
            "InputInt3",
            "InputInt4",
            "InputDouble",
            "InputScalar",
            "InputScalarN",
            "ColorEdit3",
            "ColorEdit4",
            "ColorPicker3",
            "ColorPicker4",
            "CollapsingHeader",
            "Selectable",
            "BeginListBox",
            "PlotLines",
            "PlotHistogram",
            "BeginTabItem",
            "TabItemButton",
            "TableSetupColumn",
            "TableHeader",
            "LabelText",
            "Combo",
            "ListBox",
        };

        private static readonly HashSet<string> DisplayArg0Methods = new(StringComparer.Ordinal)
        {
            "Text",
            "TextDisabled",
            "TextWrapped",
            "BulletText",
            "SeparatorText",
            "SetTooltip",
            "SetItemTooltip",
            "Value",
        };

        public static (int Patched, int Skipped) Apply(Harmony harmony, Action<string>? log = null)
        {
            int patched = 0;
            int skipped = 0;

            void TryPatch(MethodInfo method, PatchSpec spec)
            {
                if (spec.Args.Length == 0 && !spec.PinModalViewport && !spec.AdjustGaugeFlags)
                {
                    return;
                }

                try
                {
                    _patchSpecs[method] = spec;
                    harmony.Patch(method, transpiler: new HarmonyMethod(_transpilerMethod));
                    patched++;
                }
                catch (Exception ex)
                {
                    skipped++;
                    log?.Invoke($"Skipped ImGui patch {method.DeclaringType?.Name}.{method.Name}: {ex.Message}");
                }
            }

            foreach (MethodInfo method in typeof(ImGui).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                ParameterInfo[] ps = method.GetParameters();
                if (ps.Length == 0 || Array.Exists(ps, p => p.ParameterType.IsFunctionPointer))
                {
                    continue;
                }

                var specs = new List<ArgSpec>();
                bool pinModalViewport = false;
                bool adjustGaugeFlags = false;

                if (method.Name == "BeginPopupModal" && ps[0].ParameterType == typeof(ImString))
                {
                    pinModalViewport = true;
                }
                else if (method.Name == "CalcTextSize" && ps.Length >= 2 && ps[0].ParameterType == typeof(ImString) && ps[1].ParameterType == typeof(bool))
                {
                    specs.Add(new ArgSpec(0, IsWidget: false, IsCalcTextSize: true));
                }
                else if (method.Name == "TextColored" && ps.Length == 2 && ps[1].ParameterType == typeof(ImString))
                {
                    specs.Add(new ArgSpec(1, IsWidget: false));
                }
                else if (method.Name == "ProgressBar" && ps.Length >= 3 && ps[2].ParameterType == typeof(ImString))
                {
                    specs.Add(new ArgSpec(2, IsWidget: false));
                }
                else if (method.Name is "TreeNode" or "TreeNodeEx")
                {
                    if (ps.Length is 1 or 2 && ps[0].ParameterType == typeof(ImString) && (ps.Length == 1 || ps[1].ParameterType != typeof(ImString)))
                    {
                        specs.Add(new ArgSpec(0, IsWidget: true));
                    }
                    else
                    {
                        int textIdx = method.Name == "TreeNode" ? 1 : 2;
                        if (ps.Length > textIdx && ps[textIdx].ParameterType == typeof(ImString))
                        {
                            specs.Add(new ArgSpec((byte)textIdx, IsWidget: false));
                        }
                    }
                }
                else if (WidgetArg0Methods.Contains(method.Name) && ps[0].ParameterType == typeof(ImString))
                {
                    specs.Add(new ArgSpec(0, IsWidget: true));
                    if (method.Name == "Begin" && ps.Length == 2 && ps[1].ParameterType == typeof(ImGuiWindowFlags))
                    {
                        adjustGaugeFlags = true;
                    }
                    else if (method.Name is "BeginCombo" or "InputTextWithHint" or "LabelText" && ps.Length > 1 && ps[1].ParameterType == typeof(ImString))
                    {
                        specs.Add(new ArgSpec(1, IsWidget: false));
                    }
                    else if (method.Name is "PlotLines" or "PlotHistogram")
                    {
                        for (int i = 1; i < ps.Length; i++)
                        {
                            if (ps[i].ParameterType == typeof(ImString) && ps[i].Name == "overlayText")
                            {
                                specs.Add(new ArgSpec((byte)i, IsWidget: false));
                            }
                        }
                    }
                }
                else if (DisplayArg0Methods.Contains(method.Name) && ps[0].ParameterType == typeof(ImString))
                {
                    specs.Add(new ArgSpec(0, IsWidget: false));
                }

                TryPatch(method, new PatchSpec
                {
                    Args = specs.ToArray(),
                    PinModalViewport = pinModalViewport,
                    AdjustGaugeFlags = adjustGaugeFlags,
                });
            }

            foreach (MethodInfo method in typeof(ImDrawListExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (method.Name != "AddText")
                {
                    continue;
                }

                ParameterInfo[] ps = method.GetParameters();
                for (int i = 0; i < ps.Length; i++)
                {
                    if (ps[i].ParameterType == typeof(ImString))
                    {
                        TryPatch(method, new PatchSpec { Args = new[] { new ArgSpec((byte)i, IsWidget: false) } });
                        break;
                    }
                }
            }

            foreach (MethodInfo method in typeof(ImFontExtensions).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (method.Name is not ("CalcTextSizeA" or "CalcWordWrapPosition" or "RenderText"))
                {
                    continue;
                }

                ParameterInfo[] ps = method.GetParameters();
                for (int i = 0; i < ps.Length; i++)
                {
                    if (ps[i].ParameterType == typeof(ImString))
                    {
                        TryPatch(method, new PatchSpec { Args = new[] { new ArgSpec((byte)i, IsWidget: false) } });
                        break;
                    }
                }
            }

            return (patched, skipped);
        }

        private static IEnumerable<CodeInstruction> TranspileImStringArgs(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            if (_patchSpecs.TryGetValue(original, out PatchSpec? spec))
            {
                if (spec.PinModalViewport)
                {
                    yield return new CodeInstruction(OpCodes.Call, _pinModalToMainViewportMethod);
                }

                if (spec.AdjustGaugeFlags)
                {
                    yield return new CodeInstruction(OpCodes.Ldarga_S, (byte)1);
                    yield return new CodeInstruction(OpCodes.Call, _adjustGaugeWindowFlagsMethod);
                }

                foreach (ArgSpec argSpec in spec.Args)
                {
                    yield return new CodeInstruction(OpCodes.Ldarga_S, argSpec.Index);
                    if (argSpec.IsCalcTextSize)
                    {
                        yield return new CodeInstruction(OpCodes.Ldarg_1);
                        yield return new CodeInstruction(OpCodes.Call, _translateCalcTextSizeMethod);
                    }
                    else
                    {
                        yield return new CodeInstruction(OpCodes.Call, argSpec.IsWidget ? _translateWidgetMethod : _translateDisplayMethod);
                    }
                }
            }

            foreach (CodeInstruction instruction in instructions)
            {
                yield return instruction;
            }
        }
    }
}
