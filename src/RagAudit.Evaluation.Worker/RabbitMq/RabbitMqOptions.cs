using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace RagAudit.Evaluation.Worker.RabbitMq;

/// <summary>Параметры подключения Evaluation Worker к RabbitMQ.</summary>
internal sealed class RabbitMqOptions
{
    /// <summary>Раздел конфигурации с параметрами подключения.</summary>
    public const string SectionName = "Evaluation";

    /// <summary>Имя хоста брокера.</summary>
    public string RabbitHost { get; set; } = "localhost";

    /// <summary>Имя пользователя RabbitMQ.</summary>
    public string RabbitUser { get; set; } = "rag_audit";

    /// <summary>Виртуальный хост, в котором объявляются очереди.</summary>
    public string RabbitVirtualHost { get; set; } = "/";

    /// <summary>Пароль для подключения к брокеру.</summary>
    public string RabbitPassword { get; set; } = "rag-audit-local";
}

/// <summary>Регистрирует параметры и фабрику подключений RabbitMQ.</summary>
internal static class RabbitMqServiceCollectionExtensions
{
    /// <summary>Подключает настройки RabbitMQ к контейнеру зависимостей.</summary>
    /// <param name="services">Коллекция регистраций зависимостей Worker.</param>
    public static IServiceCollection AddEvaluationRabbitMq(this IServiceCollection services)
    {
        services.AddOptions<RabbitMqOptions>().BindConfiguration(RabbitMqOptions.SectionName);
        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<IOptions<RabbitMqOptions>>().Value;
            return new ConnectionFactory
            {
                HostName = options.RabbitHost,
                UserName = options.RabbitUser,
                VirtualHost = options.RabbitVirtualHost,
                Password = options.RabbitPassword,
                AutomaticRecoveryEnabled = true,
                TopologyRecoveryEnabled = true
            };
        });
        services.AddSingleton<RabbitMqConnection>();
        services.AddSingleton<IProducer, RabbitMqProducer>();
        return services;
    }
}
