import com.jpexs.decompiler.flash.SWF;
import com.jpexs.decompiler.flash.abc.ABC;
import com.jpexs.decompiler.flash.abc.ScriptPack;
import com.jpexs.decompiler.flash.abc.avm2.parser.script.AbcIndexing;
import com.jpexs.decompiler.flash.abc.avm2.parser.script.ActionScript3Parser;
import com.jpexs.decompiler.flash.abc.types.ScriptInfo;
import com.jpexs.decompiler.flash.abc.types.MethodBody;
import com.jpexs.decompiler.flash.tags.Tag;
import java.io.*;
import java.nio.file.*;
import java.util.*;

public class AppendPatch {
    public static void main(String[] args) throws Exception {
        SWF swf;
        try (InputStream in = Files.newInputStream(Path.of(args[0]))) {
            swf = new SWF(in, false);
        }
        SWF.initPlayer();
        Map<MethodBody,byte[]> originalBodies = new IdentityHashMap<>();
        Set<ABC> abcs = Collections.newSetFromMap(new IdentityHashMap<ABC,Boolean>());
        for (ScriptPack p : swf.getAS3Packs()) abcs.add(p.abc);
        for (ABC abc : abcs) for (MethodBody body : abc.bodies)
            originalBodies.put(body, body.getCodeBytes().clone());
        for (int a = 2; a < args.length; a += 2) {
            String name = args[a];
            ScriptPack pack = swf.getAS3Packs().stream()
                .filter(p -> p.getClassPath().toString().equals(name)).findFirst().orElseThrow();
            if (!pack.isSimple) throw new IllegalStateException("Not a simple class: " + name);
            ABC abc = pack.abc;
            int oldScript = pack.scriptIndex;
            int newScript = abc.script_info.size();
            int endClass = abc.instance_info.size();
            int oldMethods = abc.method_info.size();
            pack.delete(abc, true);
            AbcIndexing index = swf.getAbcIndex();
            index.selectAbc(abc);
            index.refreshAbc(abc);
            String source = Files.readString(Path.of(args[a + 1]));
            ActionScript3Parser.compile(source, abc, index, name + ".as", endClass,
                newScript, false, swf.getDocumentClass());
            abc.script_info.set(oldScript, abc.script_info.get(newScript));
            abc.script_info.remove(newScript);
            abc.script_info.get(oldScript).setModified(true);
            // Keep old, unexported definitions and all original indices intact.
            // ABC.pack() renumbers unrelated obfuscated bytecode in this game.
            ((Tag) abc.parentTag).setModified(true);
            index.refreshAbc(abc);
            System.out.println(name + ": methods " + oldMethods + " -> " + abc.method_info.size()
                + ", classes " + endClass + " -> " + abc.instance_info.size());
        }
        for (Map.Entry<MethodBody,byte[]> entry : originalBodies.entrySet())
            entry.getKey().setCodeBytes(entry.getValue());
        try (OutputStream out = Files.newOutputStream(Path.of(args[1]))) {
            swf.saveTo(out);
        }
    }
}
