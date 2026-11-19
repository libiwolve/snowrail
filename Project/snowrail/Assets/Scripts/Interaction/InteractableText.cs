using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Snowrail.Interaction
{
    public sealed class InteractableText : InteractableBase
    {
        protected override void OnInteract(GameObject interactor)
        {
            Debug.Log(Massage());
        }
    }
}
