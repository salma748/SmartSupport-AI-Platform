using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace SmartSupport_AI.PL.Infrastructure
{
    /// <summary>
    /// One place that turns exceptions thrown by BLL services into the JSON error shape
    /// { success: false, message, errors } that wwwroot/js/api.js understands.
    /// </summary>
    public class ApiExceptionFilter : IExceptionFilter
    {
        private readonly ILogger<ApiExceptionFilter> _logger;

        public ApiExceptionFilter(ILogger<ApiExceptionFilter> logger)
        {
            _logger = logger;
        }

        public void OnException(ExceptionContext context)
        {
            var (status, message) = context.Exception switch
            {
                KeyNotFoundException ex => (StatusCodes.Status404NotFound, ex.Message),
                ArgumentException ex => (StatusCodes.Status400BadRequest, ex.Message),
                InvalidOperationException ex => (StatusCodes.Status400BadRequest, ex.Message),
                _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred. Please try again.")
            };

            if (status == StatusCodes.Status500InternalServerError)
            {
                _logger.LogError(context.Exception, "Unhandled exception in API request {Path}", context.HttpContext.Request.Path);
            }

            context.Result = new ObjectResult(new { success = false, message, errors = new[] { message } })
            {
                StatusCode = status
            };
            context.ExceptionHandled = true;
        }
    }
}
