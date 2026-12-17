namespace BrightPath.Application.Lookups;

public record StudentDto(long Id, string Name);

public record TutorDto(string Id, string Name, string Subject);

public record ImportIssueDto(string RowId, string Rule, string Detail, bool Loaded);
