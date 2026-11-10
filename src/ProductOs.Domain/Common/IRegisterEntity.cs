namespace ProductOs.Domain.Common;

/// <summary>
/// Marker for a "register" entity — a record collection exposed through the common
/// register capability set (§4.1): CRUD, gaps, links, comments, history, export.
/// Concrete registers also decorate themselves with <see cref="RegisterAttribute"/>.
/// </summary>
public interface IRegisterEntity
{
    Guid Id { get; set; }
}
