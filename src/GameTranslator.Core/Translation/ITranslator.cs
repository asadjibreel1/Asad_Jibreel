namespace GameTranslator.Core.Translation;

public interface ITranslator
{
    /// <summary>Translates one English sentence to Arabic.</summary>
    string Translate(string sentence, CancellationToken ct);
}
