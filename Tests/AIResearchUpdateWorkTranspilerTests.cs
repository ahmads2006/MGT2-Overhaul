using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MGT2_OverhaulMod.Patches.AIResearch;

namespace MGT2_OverhaulMod.Tests
{
    public static class AIResearchUpdateWorkTranspilerTests
    {
        private const string GameDirectory = @"F:\SteamLibrary\steamapps\common\Mad Games Tycoon 2";

        public static void Run(TestRunner.TestContext context)
        {
            string managedDirectory = Path.Combine(
                GameDirectory,
                "Mad Games Tycoon 2_Data",
                "Managed");
            ResolveEventHandler resolver = (_, args) =>
            {
                string assemblyName = new AssemblyName(args.Name).Name + ".dll";
                string path = Path.Combine(managedDirectory, assemblyName);
                return File.Exists(path) ? Assembly.LoadFrom(path) : null;
            };

            AppDomain.CurrentDomain.AssemblyResolve += resolver;
            try
            {
                Assembly gameAssembly = Assembly.LoadFrom(
                    Path.Combine(managedDirectory, "Assembly-CSharp.dll"));
                Type employeeType = gameAssembly.GetType("characterScript", true);
                MethodInfo target = employeeType.GetMethod(
                    "UpdateWork",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    Type.EmptyTypes,
                    null);
                ILGenerator generator = PatchProcessor.CreateILGenerator(target);
                List<CodeInstruction> original = PatchProcessor
                    .GetOriginalInstructions(target, generator)
                    .ToList();
                DynamicMethod predicate = CreatePredicate(employeeType);

                List<CodeInstruction> rewritten = AIResearchUpdateWorkTranspiler
                    .Transpile(original, predicate, out bool installed)
                    .ToList();
                int taskIdIndex = original.FindIndex(instruction =>
                    IsField(instruction, "taskID"));
                int insertionIndex = taskIdIndex - 2;
                int roomNullBranchIndex = FindRoomNullBranch(original, insertionIndex);
                int taskObjectIndex = taskIdIndex + 2 < original.Count &&
                    original[taskIdIndex + 2].operand is Label taskObjectLabel
                    ? FindLabelIndex(original, taskObjectLabel)
                    : -1;
                bool startsAtEmptyStack = insertionIndex > 0 &&
                    original[insertionIndex - 1].opcode == OpCodes.Ret;
                int predicateIndex = rewritten.FindIndex(instruction =>
                    instruction.opcode == OpCodes.Call &&
                    Equals(instruction.operand, predicate));
                bool hasSafeInsertion = installed &&
                    predicateIndex >= 1 &&
                    rewritten[predicateIndex - 1].opcode == OpCodes.Ldarg_0 &&
                    rewritten[predicateIndex + 1].opcode == OpCodes.Brtrue &&
                    rewritten[predicateIndex + 2].opcode == OpCodes.Ldarg_0 &&
                    IsField(rewritten[predicateIndex + 3], "roomS_") &&
                    IsField(rewritten[predicateIndex + 4], "taskID") &&
                    startsAtEmptyStack &&
                    original[insertionIndex].labels.All(rewritten[predicateIndex - 1].labels.Contains) &&
                    roomNullBranchIndex >= 0 &&
                    original[roomNullBranchIndex].operand is Label incomingLabel &&
                    FindLabelIndex(rewritten, incomingLabel) == predicateIndex - 1;
                context.Assert(
                    hasSafeInsertion,
                    "AIResearchTranspiler: actual game UpdateWork IL receives the bypass before room/task loads at an empty-stack block with labels preserved",
                    $"insertion={insertionIndex}, incoming room branch={roomNullBranchIndex}, mapped={roomNullBranchIndex >= 0 && original[roomNullBranchIndex].operand is Label label && FindLabelIndex(rewritten, label) == predicateIndex - 1}");

                bool hasExactTaskGates = taskIdIndex >= 0 &&
                    original[taskIdIndex + 2].opcode == OpCodes.Bne_Un &&
                    taskObjectIndex == taskIdIndex + 7 &&
                    IsField(original[taskObjectIndex + 1], "roomS_") &&
                    IsField(original[taskObjectIndex + 2], "taskGameObject") &&
                    original[taskObjectIndex + 4].opcode == OpCodes.Brtrue &&
                    original[taskObjectIndex + 4].operand is Label bypassTarget &&
                    FindLabelIndex(original, bypassTarget) == taskObjectIndex + 9 &&
                    HasResetAndReturn(original, taskIdIndex + 3) &&
                    HasResetAndReturn(original, taskObjectIndex + 5);
                context.Assert(
                    hasExactTaskGates,
                    "AIResearchTranspiler: task-ID and task-object branches target the exact checked IL blocks");

                int targetIndex = -1;
                if (predicateIndex >= 0 &&
                    rewritten[predicateIndex + 1].operand is Label bypassLabel)
                {
                    targetIndex = FindLabelIndex(rewritten, bypassLabel);
                }

                int workStateStore = targetIndex < 0
                    ? -1
                    : rewritten.FindIndex(targetIndex, instruction =>
                        IsField(instruction, "iDoWork") &&
                        instruction.opcode == OpCodes.Stfld);
                string[] requiredGates =
                {
                    "objectUsingID", "objectUsingS_", "isArbeitsplatz",
                    "waitForceAnimation", "pause", "IsNoWork_Unterstuetzen",
                    "IstContractWorkWait", "IstForschungWait", "IstAutoForschung",
                    "IstTaskWait"
                };
                bool downstreamGatesRemain = targetIndex >= 0 &&
                    workStateStore > targetIndex &&
                    IsField(rewritten[targetIndex + 1], "objectUsingID") &&
                    requiredGates.All(name => rewritten
                        .Skip(targetIndex)
                        .Take(workStateStore - targetIndex)
                        .Any(instruction => MemberName(instruction) == name));
                context.Assert(
                    downstreamGatesRemain,
                    "AIResearchTranspiler: actual bypass target resumes at workstation checks before retained availability gates and iDoWork assignment");

                List<CodeInstruction> invalid = original
                    .Select(instruction => new CodeInstruction(instruction))
                    .ToList();
                CodeInstruction pauseGate = invalid.First(instruction =>
                    IsField(instruction, "pause"));
                pauseGate.operand = null;
                List<CodeInstruction> rejected = AIResearchUpdateWorkTranspiler
                    .Transpile(invalid, predicate, out bool invalidInstalled)
                    .ToList();
                context.Assert(
                    !invalidInstalled &&
                    rejected.Count == invalid.Count,
                    "AIResearchTranspiler: missing downstream pause gate disables the bypass without rewriting the method");
            }
            finally
            {
                AppDomain.CurrentDomain.AssemblyResolve -= resolver;
            }
        }

        private static DynamicMethod CreatePredicate(Type employeeType)
        {
            var predicate = new DynamicMethod(
                "AIResearchTestShouldBypass",
                typeof(bool),
                new[] { employeeType },
                typeof(AIResearchUpdateWorkTranspilerTests).Module,
                true);
            ILGenerator il = predicate.GetILGenerator();
            il.Emit(OpCodes.Ldc_I4_0);
            il.Emit(OpCodes.Ret);
            return predicate;
        }

        private static bool IsField(CodeInstruction instruction, string name)
        {
            return instruction?.operand is FieldInfo field && field.Name == name;
        }

        private static string MemberName(CodeInstruction instruction)
        {
            return (instruction?.operand as MemberInfo)?.Name;
        }

        private static int FindLabelIndex(
            IReadOnlyList<CodeInstruction> instructions,
            Label label)
        {
            for (int i = 0; i < instructions.Count; i++)
            {
                if (instructions[i].labels.Contains(label))
                    return i;
            }
            return -1;
        }

        private static int FindRoomNullBranch(
            IReadOnlyList<CodeInstruction> instructions,
            int insertionIndex)
        {
            for (int branchIndex = Math.Max(3, insertionIndex - 5);
                 branchIndex < insertionIndex;
                 branchIndex++)
            {
                if (instructions[branchIndex].opcode != OpCodes.Brtrue &&
                    instructions[branchIndex].opcode != OpCodes.Brtrue_S)
                    continue;

                if (!(instructions[branchIndex - 1].operand is MethodInfo method) ||
                    method.Name != "op_Implicit" ||
                    method.ReturnType != typeof(bool) ||
                    !(instructions[branchIndex - 2].operand is FieldInfo field) ||
                    field.Name != "roomS_")
                    continue;

                return branchIndex;
            }

            return -1;
        }

        private static bool HasResetAndReturn(
            IReadOnlyList<CodeInstruction> instructions,
            int index)
        {
            return index + 3 < instructions.Count &&
                instructions[index].opcode == OpCodes.Ldarg_0 &&
                instructions[index + 1].opcode == OpCodes.Ldc_R4 &&
                Equals(instructions[index + 1].operand, 0f) &&
                IsField(instructions[index + 2], "workProgress") &&
                instructions[index + 2].opcode == OpCodes.Stfld &&
                instructions[index + 3].opcode == OpCodes.Ret;
        }
    }
}
