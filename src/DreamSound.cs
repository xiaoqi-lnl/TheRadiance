using System;
using System.IO;
using UnityEngine;

namespace TheRadiance;

public sealed partial class Plugin
{
    private AudioClip chargeClip, dialogueClip;
    private AudioSource dreamVoice;
    private bool voicePaused;

    // Both supplied clips are canonical 16-bit PCM WAVs. Keep a dedicated
    // source so releasing E can silence the charge without muting room audio.
    private AudioClip LoadDreamClip(string name)
    {
        var path = Path.Combine(dialogueRoot, "..", "soundeffects", "theradiance-" + name + ".wav");
        if (!File.Exists(path) || !SkillAudio.IsValidPcmWave(path)) return null;
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < 44 || BitConverter.ToInt32(bytes,36)!=0x61746164 ||
            BitConverter.ToInt16(bytes,34)!=16) return null;
        int channels=BitConverter.ToInt16(bytes,22);
        int samples=BitConverter.ToInt32(bytes,40)/2;
        if (samples<=0 || samples>(bytes.Length-44)/2 || channels<1 || channels>2) return null;
        var data=new float[samples];
        for(int i=0;i<samples;i++) data[i]=BitConverter.ToInt16(bytes,44+i*2)/32768f;
        var clip=AudioClip.Create(name,samples/channels,channels,BitConverter.ToInt32(bytes,24),false);
        clip.SetData(data,0);
        return clip;
    }

    private void PlayDreamVoice(bool loop)
    {
        StopDreamVoice();
        if (SkillAudio.DreamVolume<=0) return;
        var clip=loop ? dialogueClip : chargeClip;
        if (!clip) return;
        if (!dreamVoice) dreamVoice=gameObject.AddComponent<AudioSource>();
        dreamVoice.playOnAwake=false;
        dreamVoice.spatialBlend=0;
        dreamVoice.bypassListenerEffects=true;
        dreamVoice.clip=clip;
        dreamVoice.loop=loop;
        dreamVoice.volume=loop ? 0f : DreamGain(false);
        dreamVoice.Play();
    }
    private float DreamGain(bool loop) => (loop ? .30f:.48f)*SkillAudio.DreamVolume*
        dreamRoom.game.rainWorld.options.soundEffectsVolume;
    private void StopDreamVoice()
    {
        voicePaused=false;
        if (dreamVoice && dreamVoice.clip) { dreamVoice.Stop();dreamVoice.clip=null; }
    }
    private void DisposeDreamAudio()
    {
        StopDreamVoice();
        if (dreamVoice) Destroy(dreamVoice);
        if (chargeClip) Destroy(chargeClip);
        if (dialogueClip) Destroy(dialogueClip);
    }
}
