using Microsoft.AspNetCore.Mvc.Filters;

namespace SOP.Localization;

public sealed class UiMessageLocalizationFilter : IAsyncPageFilter
{
    public Task OnPageHandlerSelectionAsync(PageHandlerSelectedContext context) => Task.CompletedTask;
    public async Task OnPageHandlerExecutionAsync(PageHandlerExecutingContext context, PageHandlerExecutionDelegate next)
    {
        await next();
        foreach (var state in context.ModelState.Values)
        {
            var errors = state.Errors.ToArray();
            state.Errors.Clear();
            foreach (var error in errors)
            {
                if (error.Exception is not null) state.Errors.Add(error.Exception);
                else
                {
                    state.Errors.Add(UiText.Message(error.ErrorMessage));
                }
            }
        }
    }
}
