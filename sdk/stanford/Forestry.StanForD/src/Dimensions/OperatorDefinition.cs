using Forestry.Serialization;

namespace Forestry.StanForD {
    /// <summary>
    /// A machine operator loaded into the machine, from StanForD <c>OperatorDefinition</c>; stems
    /// reference it through their operator key
    /// </summary>
    /// <remarks>
    /// StanForD's operator contact information holds personal data (first and last name, e-mail).
    /// Only the business name is read; personal details are never carried onto telemetries.
    /// <para>
    /// Context-only: it extends <see cref="Telemetry"/> for a mechanical reason, since deserialization materialises only
    /// telemetries, and it gives dimensions to the metrics; it is never written out (<see cref="Metric"/>)
    /// </para>
    /// </remarks>
    public sealed class OperatorDefinition : Telemetry
    {
        #region identification
        /// <summary>
        /// Operator identifier, from StanForD <c>OperatorDefinition/OperatorKey</c>; a running
        /// number created by the machine
        /// </summary>
        public int OperatorKey { get; set; }

        #endregion

        #region dimensions
        /// <summary>
        /// Business the operator works for, from StanForD
        /// <c>OperatorDefinition/ContactInformation/BusinessName</c>
        /// </summary>
        /// <remarks>
        /// Not a direct child of <c>OperatorDefinition</c>, so a policy sets it from a
        /// <c>ContactInformation</c> contextual telemetry
        /// </remarks>
        public string OperatorBusinessName { get; set; } = string.Empty;

        /// <summary>
        /// The operator's external reference, from StanForD <c>OperatorDefinition/OperatorUserID</c>
        /// </summary>
        public string OperatorUserID { get; set; } = string.Empty;
        #endregion
    }
}
