using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace MGT2_OverhaulMod.Patches.AIResearch
{
    internal static class AIResearchUpdateWorkTranspiler
    {
        internal static IEnumerable<CodeInstruction> Transpile(
            IEnumerable<CodeInstruction> instructions,
            MethodInfo eligibilityPredicate,
            out bool installed)
        {
            List<CodeInstruction> codes = instructions.ToList();
            installed = false;

            int taskIdIndex = codes.FindIndex(instruction =>
                IsField(instruction, OpCodes.Ldfld, "taskID", typeof(int), "roomScript"));
            int insertionIndex = taskIdIndex - 2;
            int roomNullBranchIndex = FindRoomNullBranch(codes, insertionIndex);
            if (taskIdIndex < 2 ||
                taskIdIndex + 2 >= codes.Count ||
                insertionIndex == 0 ||
                roomNullBranchIndex < 0 ||
                !IsOpcode(codes[insertionIndex - 1], OpCodes.Ret) ||
                !IsLdarg0(codes[insertionIndex]) ||
                !IsField(codes[insertionIndex + 1], OpCodes.Ldfld, "roomS_", null, "characterScript") ||
                !IsField(codes[taskIdIndex], OpCodes.Ldfld, "taskID", typeof(int), "roomScript") ||
                !IsOpcode(codes[taskIdIndex + 1], OpCodes.Ldc_I4_M1) ||
                !IsConditionalBranch(codes[taskIdIndex + 2], OpCodes.Bne_Un, OpCodes.Bne_Un_S) ||
                !(codes[taskIdIndex + 2].operand is Label taskObjectLabel))
            {
                return codes;
            }

            Label roomContinuationLabel = (Label)codes[roomNullBranchIndex].operand;
            int existingRoomContinuationIndex = FindLabelIndex(codes, roomContinuationLabel);
            if (existingRoomContinuationIndex >= 0 &&
                existingRoomContinuationIndex != insertionIndex)
            {
                return codes;
            }

            int taskObjectIndex = FindLabelIndex(codes, taskObjectLabel);
            if (taskObjectIndex < 0 ||
                taskObjectIndex + 5 >= codes.Count ||
                taskObjectIndex != taskIdIndex + 7 ||
                !IsLdarg0(codes[taskObjectIndex]) ||
                !IsField(codes[taskObjectIndex + 1], OpCodes.Ldfld, "roomS_", null, "characterScript") ||
                !IsField(codes[taskObjectIndex + 2], OpCodes.Ldfld, "taskGameObject", null, "roomScript") ||
                !HasImplicitUnityObjectConversion(codes[taskObjectIndex + 3]) ||
                !IsConditionalBranch(codes[taskObjectIndex + 4], OpCodes.Brtrue, OpCodes.Brtrue_S) ||
                !(codes[taskObjectIndex + 4].operand is Label bypassLabel) ||
                FindLabelIndex(codes, bypassLabel) != taskObjectIndex + 9 ||
                !HasResetAndReturn(codes, taskIdIndex + 3, "workProgress") ||
                !HasResetAndReturn(codes, taskObjectIndex + 5, "workProgress") ||
                !TargetIsWorkstationGate(codes, bypassLabel) ||
                !HasRequiredSchedulerGates(codes, bypassLabel) ||
                eligibilityPredicate == null ||
                !eligibilityPredicate.IsStatic ||
                eligibilityPredicate.ReturnType != typeof(bool) ||
                eligibilityPredicate.GetParameters().Length != 1 ||
                eligibilityPredicate.GetParameters()[0].ParameterType.Name != "characterScript")
            {
                return codes;
            }

            var injectedHead = new CodeInstruction(OpCodes.Ldarg_0);
            injectedHead.labels.AddRange(codes[insertionIndex].labels);
            if (!injectedHead.labels.Contains(roomContinuationLabel))
                injectedHead.labels.Add(roomContinuationLabel);
            codes[insertionIndex].labels.Clear();
            injectedHead.blocks.AddRange(codes[insertionIndex].blocks);
            codes[insertionIndex].blocks.Clear();

            codes.InsertRange(insertionIndex, new[]
            {
                injectedHead,
                new CodeInstruction(OpCodes.Call, eligibilityPredicate),
                new CodeInstruction(OpCodes.Brtrue, bypassLabel)
            });
            installed = true;
            return codes;
        }

        private static int FindRoomNullBranch(
            IReadOnlyList<CodeInstruction> codes,
            int insertionIndex)
        {
            for (int branchIndex = Math.Max(3, insertionIndex - 5);
                 branchIndex < insertionIndex;
                 branchIndex++)
            {
                if (!IsConditionalBranch(
                        codes[branchIndex],
                        OpCodes.Brtrue,
                        OpCodes.Brtrue_S) ||
                    !(codes[branchIndex].operand is Label) ||
                    !HasImplicitUnityObjectConversion(codes[branchIndex - 1]) ||
                    !IsField(
                        codes[branchIndex - 2],
                        OpCodes.Ldfld,
                        "roomS_",
                        null,
                        "characterScript") ||
                    !IsLdarg0(codes[branchIndex - 3]) ||
                    branchIndex + 5 != insertionIndex ||
                    !HasResetAndReturn(codes, branchIndex + 1, "workProgress"))
                {
                    continue;
                }

                return branchIndex;
            }

            return -1;
        }

        private static bool TargetIsWorkstationGate(
            IReadOnlyList<CodeInstruction> codes,
            Label bypassLabel)
        {
            int index = FindLabelIndex(codes, bypassLabel);
            return index >= 0 &&
                index + 3 < codes.Count &&
                IsLdarg0(codes[index]) &&
                IsField(codes[index + 1], OpCodes.Ldfld, "objectUsingID", typeof(int), "characterScript") &&
                IsOpcode(codes[index + 2], OpCodes.Ldc_I4_M1) &&
                IsConditionalBranch(codes[index + 3], OpCodes.Bne_Un, OpCodes.Bne_Un_S);
        }

        private static bool HasRequiredSchedulerGates(
            IReadOnlyList<CodeInstruction> codes,
            Label bypassLabel)
        {
            int start = FindLabelIndex(codes, bypassLabel);
            if (start < 0)
                return false;

            int workStateStore = -1;
            for (int i = start; i < codes.Count; i++)
            {
                if (IsField(codes[i], OpCodes.Stfld, "iDoWork", typeof(bool), "characterScript"))
                {
                    workStateStore = i;
                    break;
                }
            }

            if (workStateStore < 0)
                return false;

            IReadOnlyList<CodeInstruction> scheduler = codes.Skip(start).Take(workStateStore - start).ToArray();
            string[] requiredFields =
            {
                "objectUsingID", "objectUsingS_", "isArbeitsplatz",
                "waitForceAnimation", "pause"
            };
            string[] requiredMethods =
            {
                "IsNoWork_Unterstuetzen", "IstContractWorkWait",
                "IstForschungWait", "IstAutoForschung", "IstTaskWait"
            };

            return requiredFields.All(name => scheduler.Any(instruction => HasMemberName(instruction, name))) &&
                requiredMethods.All(name => scheduler.Any(instruction =>
                    instruction.operand is MethodInfo method &&
                    method.Name == name));
        }

        private static bool HasResetAndReturn(
            IReadOnlyList<CodeInstruction> codes,
            int index,
            string progressField)
        {
            return index + 3 < codes.Count &&
                IsLdarg0(codes[index]) &&
                IsOpcode(codes[index + 1], OpCodes.Ldc_R4) &&
                Equals(codes[index + 1].operand, 0f) &&
                IsField(codes[index + 2], OpCodes.Stfld, progressField, typeof(float), "characterScript") &&
                IsOpcode(codes[index + 3], OpCodes.Ret);
        }

        private static bool HasImplicitUnityObjectConversion(CodeInstruction instruction)
        {
            if (!(instruction.operand is MethodInfo method) ||
                method.Name != "op_Implicit" ||
                method.ReturnType != typeof(bool) ||
                method.GetParameters().Length != 1)
            {
                return false;
            }

            return method.DeclaringType?.FullName == "UnityEngine.Object";
        }

        private static int FindLabelIndex(
            IReadOnlyList<CodeInstruction> codes,
            Label label)
        {
            return codes
                .Select((instruction, index) => new { instruction, index })
                .Where(item => item.instruction.labels.Contains(label))
                .Select(item => item.index)
                .DefaultIfEmpty(-1)
                .First();
        }

        private static bool IsField(
            CodeInstruction instruction,
            OpCode opcode,
            string fieldName,
            Type fieldType,
            string declaringTypeName)
        {
            if (!IsOpcode(instruction, opcode) ||
                !(instruction.operand is FieldInfo field) ||
                field.Name != fieldName ||
                field.DeclaringType?.Name != declaringTypeName)
            {
                return false;
            }

            return fieldType == null || field.FieldType == fieldType;
        }

        private static bool HasMemberName(CodeInstruction instruction, string name)
        {
            return instruction.operand is MemberInfo member && member.Name == name;
        }

        private static bool IsLdarg0(CodeInstruction instruction)
        {
            return IsOpcode(instruction, OpCodes.Ldarg_0);
        }

        private static bool IsConditionalBranch(
            CodeInstruction instruction,
            OpCode longOpcode,
            OpCode shortOpcode)
        {
            return IsOpcode(instruction, longOpcode) || IsOpcode(instruction, shortOpcode);
        }

        private static bool IsOpcode(CodeInstruction instruction, OpCode opcode)
        {
            return instruction != null && instruction.opcode == opcode;
        }
    }
}
