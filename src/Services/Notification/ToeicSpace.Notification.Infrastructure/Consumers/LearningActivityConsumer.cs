using MassTransit;
using MediatR;
using ToeicSpace.BuildingBlocks.Messaging.Events;
using ToeicSpace.Notification.Application.Features.Notifications.Commands.CreateNotification;

namespace ToeicSpace.Notification.Infrastructure.Consumers;

public sealed class LearningActivityConsumer(ISender sender) : IConsumer<LearningActivityIntegrationEvent>
{
    public Task Consume(ConsumeContext<LearningActivityIntegrationEvent> context) =>
        sender.Send(ToCommand(context.Message), context.CancellationToken);

    public static CreateNotificationCommand ToCommand(LearningActivityIntegrationEvent message)
    {
        var name = message.DisplayName;
        var (source, title, body) = message.Activity switch
        {
            "PaymentSucceeded" => ("Payment", "Thanh toán thành công", $"Đơn hàng {name} đã được xác nhận thanh toán."),
            "ClassEnrolled" => ("Classroom", "Đã ghi danh vào lớp", $"Bạn đã được thêm vào lớp {name}."),
            "ScheduleChanged" => ("Classroom", "Lịch học đã thay đổi", $"Vui lòng kiểm tra lịch học mới của lớp {name}."),
            "CourseEnrolled" => ("Content", "Ghi danh thành công", $"Bạn đã có thể học khóa {name}."),
            "MaterialPublished" => ("Content", "Có tài liệu mới", $"Bài học “{name}” có tài liệu mới."),
            _ => throw new ArgumentException("Unknown learning activity.", nameof(message))
        };
        return new(message.RecipientIds, title, body, message.Activity, source, message.Id, message.ResourceId, null);
    }
}

public sealed class LearningActivityConsumerDefinition : ConsumerDefinition<LearningActivityConsumer>
{
    public LearningActivityConsumerDefinition() => EndpointName = "notification-learning-activity";

    protected override void ConfigureConsumer(IReceiveEndpointConfigurator endpoint,
        IConsumerConfigurator<LearningActivityConsumer> consumer, IRegistrationContext context) =>
        NotificationConsumerRetry.Configure(endpoint);
}
