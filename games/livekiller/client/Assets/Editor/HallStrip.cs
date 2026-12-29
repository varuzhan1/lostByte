using System.Collections.Generic;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEngine;

// The drawn room belongs to checks on a computer. A phone gets the real one, so the shader does not go there.
class HallStrip : IPreprocessShaders {
    public int callbackOrder => 0;
    public void OnProcessShader(Shader shader,ShaderSnippetData snippet,IList<ShaderCompilerData> data){
#if UNITY_IOS || UNITY_ANDROID
        if(shader.name.Contains("Hall"))data.Clear();
#endif
    }
}
