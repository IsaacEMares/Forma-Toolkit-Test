# Forma extension SDK 1

## Compatibility

| Item | Supported |
| --- | --- |
| Core package | 0.9.2 |
| Editor verified | Unity 6000.7.1f1 on Windows |
| Package minimum | Unity 6000.0 as declared in package.json. Earlier 6.x releases untested |
| Provider contract | API 1 exactly |
| Source record | Schema 1, including records without provider payloads |
| Payload readers | Inclusive MinFormat through Format |
| Payload writers | Current Format only |
| Capability lookup | Exact provider ID, kind, capability ID and positive integer version |

No SDK 1 capabilities are deprecated. A provider can pass a replacement note as the last argument to Command, Inspector, Validator or Bake. Keep the previous handler available while projects rely on it. The SDK window displays the note. Never reuse a capability ID and version for different semantics.

## Try the included provider

1. In Package Manager, select Forma Core and import the Frame provider sample. Alternatively copy Samples~/FrameProvider into Assets once. Keep the Editor assembly separate.
2. Save a scene containing a Forma Source Record. Select that object and open Tools → Forma → SDK and Compatibility.
3. Enter 0.375 as Command input. Preview margin v1, then apply. Inspect summary v1. The example stores a frame preset, including an example finish. It changes no geometry.
4. Preview preset v1 and apply to write the encoded preset to the transaction output directory. Save the scene. Undo changes the manifest pointer as well as the record.
5. If the sample is absent, the inspector lists its format. Core retains the exact Base64 payload until a compatible provider is registered again.

## Implement a provider

The complete example lives in Samples~/FrameProvider/Editor/FrameProvider.cs. Its assembly references Forma.Core and Forma.Core.Editor. No dependency points from Core to a provider. Use a stable ID unique to your package. One source record can have one payload per provider ID.

Use InitializeOnLoad to register once per editor domain. Retain the IDisposable returned by FormaSdk.Register and dispose it before assembly reload or when disabling the integration. Duplicate registrations fail without replacing the active provider. Registering again requires a fresh preview.

IFormaCodec.Create returns detached defaults. Read receives the stored format and a new byte array. Write returns bytes in the current format. Keep scene object references out of the payload and use persistent IDs for references. Only the provider interprets its bytes. Never deserialize arbitrary executable types. Codecs should reject malformed data.

Commands operate on detached values and return the updated value. Inspectors return text. Validators return null on success or a diagnostic. Bake steps return bytes. Use deterministic callbacks without side effects. Core catches callback exceptions, checks revisions and registration identity before committing, and owns Undo, prefab recording and file staging. This is trusted Editor code. Unity plugins retain normal Editor permissions. Forma does not run provider callbacks inside sandbox branches.

### Invoke a command from an editor tool

```csharp
using Forma;
using Forma.Editor;
using UnityEngine;

public static class FrameExample
{
    public static void Apply(FormaRecord record)
    {
        if (!FormaSdk.Prepare(record, "example.frame", CapabilityKind.Command,
            "margin", 1, "0.25", record.Revision, out var edit, out var message))
        {
            Debug.LogWarning(message);
            return;
        }
        if (!edit.Commit(out _, out var issue)) Debug.LogWarning(issue);
    }
}
```

### Optional adapter boundaries

Use a separate optional Editor assembly for each integration. Only that assembly references its external library. Use package version defines and define constraints when the external package is optional. A missing optional assembly should leave no provider-specific serialized component on the source object.

| AdapterArea | Intended integration |
| --- | --- |
| Rendering | Pipeline or material conversion |
| Camera | Camera and lens presets |
| Navigation | Navigation settings or bake data |
| Networking | Replication descriptors |
| ExternalFormat | Import and export codecs |
| General | Independent tools |

```csharp
foreach (var provider in FormaSdk.Adapters(AdapterArea.ExternalFormat))
{
    var export = provider.Find(CapabilityKind.Bake, "export", 1);
    if (export != null) UnityEngine.Debug.Log(provider.Id);
}
```

The areas are independently discoverable extension points. The Core package supplies no third-party rendering, camera, navigation, networking or file format implementation.

## Repeat the compatibility test

Use a disposable project with Core installed. Copy Tests~/SdkCheck.cs into Assets/Editor. Start a separate Unity batch process for each phase. Use the same project throughout.

1. Import only the sample folder and run SdkCheck.Install.
2. Temporarily exclude the entire FrameProvider.cs source from compilation. Run SdkCheck.Missing. The fixture checks type absence, saves a Core edit and tests isolated version readers.
3. Restore the sample, then run SdkCheck.Reinstall. Check the exact bytes, decoded values and unrelated height parameter.

Each run takes the normal Unity -executeMethod argument. Check for FORMA FAILED or exceptions even when Unity returns a zero process exit code.


Section 02.02 allows provider source commands inside the currently open prefab contents. The surrounding scene, other preview scenes and prefab-stage bakes remain unavailable to provider edits.
