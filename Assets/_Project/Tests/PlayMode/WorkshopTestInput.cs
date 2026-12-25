using System.Collections;
using UnityEngine;

public static class WorkshopTestInput
{
    public static IEnumerator Interact(float settle = 1.2f)
    {
        yield return PlayInput.Click();
        yield return new WaitForSeconds(settle);
    }
}
