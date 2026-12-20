namespace Rok.Application.Dto;

public class CountryDto
{
    public override string ToString() => English;

    public long Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string English { get; set; } = string.Empty;

    public string French { get; set; } = string.Empty;
}