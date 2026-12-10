using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using SmartSupport_AI.PL.Infrastructure;
using Xunit;

namespace SmartSupport_AI.Tests
{
    public class ApiExceptionFilterTests
    {
        private static ExceptionContext Run(Exception exception)
        {
            var context = new ExceptionContext(
                new ActionContext(new DefaultHttpContext(), new RouteData(), new ActionDescriptor()),
                new List<IFilterMetadata>())
            {
                Exception = exception
            };

            new ApiExceptionFilter(NullLogger<ApiExceptionFilter>.Instance).OnException(context);
            return context;
        }

        [Theory]
        [InlineData(typeof(KeyNotFoundException), 404)]
        [InlineData(typeof(ArgumentException), 400)]
        [InlineData(typeof(InvalidOperationException), 400)]
        [InlineData(typeof(NotSupportedException), 500)]
        public void Maps_exceptions_to_status_codes(Type exceptionType, int expectedStatus)
        {
            var exception = (Exception)Activator.CreateInstance(exceptionType, "problem")!;

            var context = Run(exception);

            var result = Assert.IsType<ObjectResult>(context.Result);
            Assert.Equal(expectedStatus, result.StatusCode);
            Assert.True(context.ExceptionHandled);
        }

        [Fact]
        public void Does_not_leak_internal_error_details()
        {
            var context = Run(new NotSupportedException("secret stack detail"));

            var result = Assert.IsType<ObjectResult>(context.Result);
            Assert.DoesNotContain("secret stack detail", result.Value!.ToString());
        }
    }
}
