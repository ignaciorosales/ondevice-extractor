using Extractor.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Extractor.Onnx;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers ONNX Runtime GenAI as the app's <see cref="ITextGenerator"/>.
    /// Switching runtimes = another project with its own Add…() and swapping this one call.
    /// </summary>
    public static IServiceCollection AddOnnxGenAiTextGenerator(this IServiceCollection services, string modelPath) =>
        services.AddSingleton<ITextGenerator>(sp =>
            new OnnxGenAiTextGenerator(modelPath, sp.GetRequiredService<ILogger<OnnxGenAiTextGenerator>>()));
}
