import com.jpexs.decompiler.flash.SWF;
import com.jpexs.decompiler.flash.abc.*;
import com.jpexs.decompiler.flash.abc.types.*;
import com.jpexs.decompiler.flash.abc.types.traits.*;
import com.jpexs.decompiler.flash.tags.Tag;
import java.nio.file.*;
import java.util.*;

/** Change only the constructor default; leave the preference loader and toggle intact. */
public class AutosaveDefault {
    public static void main(String[] args) throws Exception {
        SWF swf = new SWF(Files.newInputStream(Path.of(args[0])), false);
        ScriptPack p = swf.getAS3Packs().stream().filter(s -> s.getClassPath().toString().equals("GUIEscMenu")).findFirst().orElseThrow();
        ABC abc = p.abc;
        TraitClass cls = (TraitClass)abc.script_info.get(p.scriptIndex).traits.traits.stream().filter(t -> t instanceof TraitClass).findFirst().orElseThrow();
        int init = abc.instance_info.get(cls.class_info).iinit_index;
        MethodBody body = abc.bodies.stream().filter(b -> b.method_info == init).findFirst().orElseThrow();
        var code = body.getCode().code;
        byte[] bytes = body.getCodeBytes().clone();
        int matches = 0;
        for (int i = 1; i < code.size(); i++) {
            var instruction = code.get(i);
            if (!List.of("initproperty", "setproperty").contains(instruction.definition.instructionName)) continue;
            String name = abc.constants.getString(abc.constants.getMultiname(instruction.operands[0]).name_index);
            if (!name.equals("bAutosave")) continue;
            var previous = code.get(i - 1);
            if (!previous.definition.instructionName.equals("pushtrue")) throw new IllegalStateException("Unexpected default: " + previous.definition.instructionName);
            int address = (int)previous.getAddress();
            if (bytes[address] != 0x26) throw new IllegalStateException("Unexpected opcode");
            bytes[address] = 0x27;
            matches++;
        }
        if (matches != 1) throw new IllegalStateException("Expected one autosave default, got " + matches);
        body.setCodeBytes(bytes);
        ((Tag)abc.parentTag).setModified(true);
        try (var out = Files.newOutputStream(Path.of(args[1]))) { swf.saveTo(out); }
        System.out.println("Patched GUIEscMenu.bAutosave default: true -> false");
    }
}


