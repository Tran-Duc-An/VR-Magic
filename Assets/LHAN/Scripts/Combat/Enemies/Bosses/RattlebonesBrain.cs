using System.Collections;
using System.Linq;
using LHAN.Combat;
using LHAN.Core;
using UnityEngine;

namespace LHAN.Combat
{
    public sealed class RattlebonesBrain : BossBrain
    {
        protected override IEnumerator PhaseLoop(int phase)
        {
            if (phase == 1)
            {
                while (IsAlive)
                {
                    for (int chop = 0; chop < 3; chop++)
                    {
                        FacePlayer();
                        yield return new WaitForSeconds(0.6f);
                        DamagePlayerArea(transform.position + transform.forward * 1.75f, 2.2f, 1);
                        yield return new WaitForSeconds(0.35f);
                    }
                    FacePlayer();
                    yield return new WaitForSeconds(0.8f);
                    Vector3 charge = transform.forward;
                    for (float t = 0f; t < 1.2f; t += Time.deltaTime)
                    {
                        transform.position += charge * 10f * Time.deltaTime;
                        if (t > 0.35f) DamagePlayerArea(transform.position, 1.2f, 2);
                        yield return null;
                    }
                    yield return new WaitForSeconds(1.5f);
                }
            }
            else if (phase == 2)
            {
                while (IsAlive && Phase == 2)
                {
                    yield return new WaitForSeconds(1f);
                    for (float t = 0f; t < 3f; t += Time.deltaTime)
                    {
                        MoveTowardPlayer(3f);
                        DamagePlayerArea(transform.position, 3f, 1);
                        yield return new WaitForSeconds(0.5f);
                    }
                    yield return new WaitForSeconds(1f);
                    for (int ring = 0; ring < 3; ring++)
                    {
                        DamagePlayerArea(transform.position, 3.5f + ring * 3f, 2);
                        yield return new WaitForSeconds(0.6f);
                    }
                    yield return new WaitForSeconds(1.5f);
                }
            }
            else
            {
                float nextBeam = Time.time + 15f;
                bool chopNext = true;
                while (IsAlive && Phase == 3)
                {
                    if (Time.time >= nextBeam)
                    {
                        yield return new WaitForSeconds(1.2f);
                        for (int beam = 0; beam < 12; beam++)
                        {
                            transform.Rotate(Vector3.up, 120f * 0.25f);
                            DamagePlayerArea(transform.position + transform.forward * 7f, 1f, 2);
                            yield return new WaitForSeconds(0.25f);
                        }
                        nextBeam = Time.time + 15f;
                    }
                    else if (chopNext)
                    {
                        FacePlayer();
                        yield return new WaitForSeconds(0.6f * 0.8f);
                        DamagePlayerArea(transform.position + transform.forward * 2f, 2.5f, 1);
                    }
                    else
                    {
                        yield return new WaitForSeconds(0.8f * 0.8f);
                        Vector3 dir = transform.forward;
                        for (float t = 0f; t < 1.2f; t += Time.deltaTime)
                        {
                            transform.position += dir * 10f * Time.deltaTime;
                            DamagePlayerArea(transform.position, 1.2f, 2);
                            yield return null;
                        }
                    }
                    chopNext = !chopNext;
                    yield return new WaitForSeconds(1f);
                }
            }
        }
    }
}
