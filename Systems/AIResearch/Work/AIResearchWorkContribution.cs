using System;
using System.Threading;

namespace MGT2_OverhaulMod.Systems.AIResearch.Work
{
    public enum AIResearchContributionStatus
    {
        Pending,
        Applied,
        Rejected,
        Duplicate
    }

    public sealed class AIResearchWorkContribution
    {
        private readonly object _processingLock = new object();
        private AIResearchContributionStatus _processingStatus;
        private string _processingMessage;

        public Guid ContributionEpoch { get; }
        public long ContributionSequence { get; }
        public int EmployeeId { get; }
        public int DepartmentId { get; }
        public float WorkAmount { get; }
        public string ResearchNodeId { get; }
        public int EmployeeProfession { get; }
        public int PhysicalRoomType { get; }
        public bool AssignedToDepartment { get; }
        public AIResearchContributionStatus ProcessingStatus
        {
            get { lock (_processingLock) { return _processingStatus; } }
        }
        public string ProcessingMessage
        {
            get { lock (_processingLock) { return _processingMessage; } }
        }
        internal Func<bool> RevalidateAssignment { get; }
        private readonly Action _onAccepted;
        private int _acceptedSideEffectApplied;

        public AIResearchWorkContribution(
            Guid contributionEpoch,
            long contributionSequence,
            int employeeId,
            int departmentId,
            float workAmount,
            int employeeProfession,
            int physicalRoomType,
            bool assignedToDepartment,
            Func<bool> revalidateAssignment,
            string researchNodeId = null,
            Action onAccepted = null)
        {
            ContributionEpoch = contributionEpoch;
            ContributionSequence = contributionSequence;
            EmployeeId = employeeId;
            DepartmentId = departmentId;
            WorkAmount = workAmount;
            ResearchNodeId = researchNodeId;
            EmployeeProfession = employeeProfession;
            PhysicalRoomType = physicalRoomType;
            AssignedToDepartment = assignedToDepartment;
            RevalidateAssignment = revalidateAssignment;
            _onAccepted = onAccepted;
        }

        internal bool Complete(AIResearchContributionStatus status, string message)
        {
            if (status == AIResearchContributionStatus.Pending)
                throw new ArgumentOutOfRangeException(nameof(status));

            lock (_processingLock)
            {
                if (_processingStatus != AIResearchContributionStatus.Pending)
                    return false;

                _processingMessage = message;
                _processingStatus = status;
                return true;
            }
        }

        internal void ApplyAcceptedSideEffect()
        {
            if (Interlocked.Exchange(ref _acceptedSideEffectApplied, 1) == 0)
                _onAccepted?.Invoke();
        }
    }

    public sealed class AIResearchWorkSessionStartedEvent
    {
        public int EmployeeId { get; }
        public int DepartmentId { get; }

        public AIResearchWorkSessionStartedEvent(int employeeId, int departmentId)
        {
            EmployeeId = employeeId;
            DepartmentId = departmentId;
        }
    }

    public sealed class AIResearchWorkSessionEndedEvent
    {
        public int EmployeeId { get; }
        public int DepartmentId { get; }

        public AIResearchWorkSessionEndedEvent(int employeeId, int departmentId)
        {
            EmployeeId = employeeId;
            DepartmentId = departmentId;
        }
    }
}
