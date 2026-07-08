using CounterStrikeSharp.API.Core;

namespace Brics.Managers
{
    /// <summary>
    /// Interface para gerenciamento de imagem de level (Faceit)
    /// </summary>
    public interface IFaceitLevelManager
    {
        void AplicarImagemLevel(CCSPlayerController player, int level);
    }

    /// <summary>
    /// Implementação do gerenciador de imagem de level (Faceit)
    /// </summary>
    public class FaceitLevelManager : IFaceitLevelManager
    {
        public void AplicarImagemLevel(CCSPlayerController player, int level)
        {
            // TODO: Implementar lógica para aplicar imagem do level Faceit ao usuário
            // Exemplo: player.SetCustomImage(GetLevelImage(level));
        }

        // Método auxiliar para obter o caminho da imagem do level
        private string GetLevelImage(int level)
        {
            // Exemplo: retornar caminho da imagem baseado no level
            return $"images/faceit/level_{level}.png";
        }
    }
}
