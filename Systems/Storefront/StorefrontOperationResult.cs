using System;

namespace MGT2_OverhaulMod.Systems.Storefront
{
    /// <summary>
    /// Represents the outcome of an operation executed by <see cref="StorefrontManager"/>.
    /// Encapsulates success status and human-readable diagnostic error messages without throwing exceptions.
    /// </summary>
    public class StorefrontOperationResult
    {
        /// <summary>Whether the operation completed successfully.</summary>
        public bool Success { get; }

        /// <summary>Diagnostic error message if the operation failed; null on success.</summary>
        public string ErrorMessage { get; }

        protected StorefrontOperationResult(bool success, string errorMessage)
        {
            Success = success;
            ErrorMessage = errorMessage;
        }

        /// <summary>Creates a successful operation result.</summary>
        public static StorefrontOperationResult Ok() =>
            new StorefrontOperationResult(true, null);

        /// <summary>Creates a failed operation result with the specified error message.</summary>
        public static StorefrontOperationResult Fail(string errorMessage) =>
            new StorefrontOperationResult(false, errorMessage ?? "Unknown operation failure.");

        public override string ToString() =>
            Success ? "StorefrontOperationResult: Success" : $"StorefrontOperationResult: Failed ({ErrorMessage})";
    }

    /// <summary>
    /// Generic operation result carrying an output entity of type <typeparamref name="T"/> upon success.
    /// </summary>
    public class StorefrontOperationResult<T> : StorefrontOperationResult
    {
        /// <summary>The payload produced by the successful operation; default(T) on failure.</summary>
        public T Value { get; }

        private StorefrontOperationResult(bool success, T value, string errorMessage)
            : base(success, errorMessage)
        {
            Value = value;
        }

        /// <summary>Creates a successful operation result containing <paramref name="value"/>.</summary>
        public static StorefrontOperationResult<T> Ok(T value) =>
            new StorefrontOperationResult<T>(true, value, null);

        /// <summary>Creates a failed operation result with the specified error message.</summary>
        public new static StorefrontOperationResult<T> Fail(string errorMessage) =>
            new StorefrontOperationResult<T>(false, default, errorMessage ?? "Unknown operation failure.");

        public override string ToString() =>
            Success ? $"StorefrontOperationResult<{typeof(T).Name}>: Success ({Value})" : $"StorefrontOperationResult<{typeof(T).Name}>: Failed ({ErrorMessage})";
    }
}

