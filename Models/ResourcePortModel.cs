using Blazor.Diagrams.Core.Anchors;
using Blazor.Diagrams.Core.Models;
using Blazor.Diagrams.Core.Models.Base;

namespace CaptainArchitect.Models;

public enum PortDirection
{
    Input,
    Output
}

public class ResourcePortModel : PortModel
{
    public string ProductId { get; }
    public PortDirection Direction { get; }

    /// <summary>
    /// Événement déclenché lorsqu'un utilisateur tente de relier deux Import Bus
    /// issus du même Export Bus sur une même entrée.
    /// </summary>
    public static event Action? OnDuplicateBusConnectionAttempt;

    /// <summary>
    /// Anti-rebond pour éviter de spammer le message pendant le survol de la souris (mouse move).
    /// </summary>
    private static DateTime _lastWarningTime = DateTime.MinValue;

    public ResourcePortModel(string productId, NodeModel parent, PortDirection direction, PortAlignment alignment)
        : base(parent, alignment)
    {
        ProductId = productId;
        Direction = direction;
    }

    // Règle de validation native appelée par Blazor.Diagrams au lâcher de la souris
    public override bool CanAttachTo(ILinkable other)
    {
        // 1. On ne peut se lier qu'à un autre port
        if (other is not ResourcePortModel targetPort)
            return false;

        // 2. Pas de lien sur la même machine
        if (targetPort.Parent == this.Parent)
            return false;

        // 3. Une sortie doit aller vers une entrée (ou inversement)
        if (this.Direction == targetPort.Direction)
            return false;

        // 4.Les deux ports doivent partager exactement la même ressource
        if (!string.Equals(this.ProductId, targetPort.ProductId, StringComparison.OrdinalIgnoreCase))
            return false;

        // Lorsqu'un utilisateur étire un câble vers un port déjà branché à cette même sortie,
        // `Blazor.Diagrams` interroge `CanAttachTo`[cite: 5].
        // La condition parcourt la collection `this.Links` :
        // si un lien relie déjà ce port au port cible, `alreadyConnected` vaut `true`
        // et la méthode renvoie `false`[cite: 5].
        // Le câble refusera alors de s'ancrer et disparaîtra au relâchement du clic.

        // 5. Interdire le doublon : vérifier si un lien existe déjà entre ces deux ports
        bool alreadyConnected = this.Links.Any(link =>
        {
            var srcPort = (link.Source as SinglePortAnchor)?.Port;
            var tgtPort = (link.Target as SinglePortAnchor)?.Port;

            return (srcPort == targetPort || tgtPort == targetPort);
        });

        if (alreadyConnected)
            return false;

        // 6. Interdire de relier 2 Import Bus issus du même Export Bus sur la même entrée
        var outputPort = this.Direction == PortDirection.Output ? this : targetPort;
        var inputPort = this.Direction == PortDirection.Input ? this : targetPort;

        if (outputPort.Parent is PortalNodeModel { Direction: PortalDirection.Import } incomingImport
            && !string.IsNullOrWhiteSpace(incomingImport.SourceExportPortalId))
        {
            // Vérifie tous les liens déjà branchés sur ce port d'entrée
            bool sameExportAlreadyConnected = inputPort.Links.Any(link =>
            {
                var src = (link.Source as SinglePortAnchor)?.Port;
                var tgt = (link.Target as SinglePortAnchor)?.Port;
                var otherEnd = (src == inputPort) ? tgt : src;

                return otherEnd?.Parent is PortalNodeModel { Direction: PortalDirection.Import } existingImport
                       && existingImport.Id != incomingImport.Id
                       && existingImport.SourceExportPortalId == incomingImport.SourceExportPortalId;
            });

            if (sameExportAlreadyConnected)
            {
                // Affiche le message une seule fois par tentative (évite le spam au survol)
                if ((DateTime.UtcNow - _lastWarningTime).TotalSeconds > 1.5)
                {
                    _lastWarningTime = DateTime.UtcNow;
                    OnDuplicateBusConnectionAttempt?.Invoke();
                }

                return false;
            }
        }

        return true;
    }
}