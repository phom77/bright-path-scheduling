using BrightPath.Application.Lookups;

namespace BrightPath.Application.Abstractions;

/// <summary>Read-only lists for the front-desk page.</summary>
public interface ILookupQueries
{
    Task<List<StudentDto>> ListStudentsAsync();
    Task<List<TutorDto>> ListTutorsAsync();
    Task<List<string>> ListRoomsAsync();
    Task<List<ImportIssueDto>> ListImportIssuesAsync();
}

/// <summary>Checks that the database answers.</summary>
public interface IHealthProbe
{
    Task PingAsync();
}
