import com.jpexs.decompiler.flash.SWF;
import com.jpexs.decompiler.flash.abc.*;
import com.jpexs.decompiler.flash.abc.types.*;
import com.jpexs.decompiler.flash.abc.types.traits.*;
import com.jpexs.decompiler.flash.abc.avm2.instructions.AVM2Instruction;
import com.jpexs.decompiler.flash.tags.Tag;
import java.io.*;
import java.nio.file.*;
import java.util.*;

/** Insert only small guards into the original, obfuscated method bodies. */
public class StationaryCrateBytecode {
    static class Code {
        ABC abc;
        ByteArrayOutputStream out = new ByteArrayOutputStream();
        Map<String,Integer> labels = new HashMap<>();
        Map<Integer,String> branches = new LinkedHashMap<>();
        Code(ABC abc) { this.abc = abc; }
        int property(String name) { return abc.constants.getPublicQnameId(name, true); }
        void op(int opcode, int... args) { out.writeBytes(new AVM2Instruction(0,opcode,args).getBytes()); }
        void prop(String name) { op(0x66,property(name)); }
        void str(String value) { op(0x2c,abc.constants.getStringId(value,true)); }
        void call(String name,int argc) { op(0x46,property(name),argc); }
        void jump(int opcode,String label) {
            branches.put(out.size(),label); op(opcode,0);
        }
        void label(String label) { labels.put(label,out.size()); }
        byte[] bytes() {
            byte[] raw=out.toByteArray();
            for(var entry:branches.entrySet()) {
                int pc=entry.getKey(), offset=labels.get(entry.getValue())-pc-4;
                raw[pc+1]=(byte)offset; raw[pc+2]=(byte)(offset>>8); raw[pc+3]=(byte)(offset>>16);
            }
            return raw;
        }
        // Resolve the three subgroups against the active NSE load order.
        void stationaryStorageId() {
            for (String id : List.of("27.8","27.9","27.12")) {
                op(0x2a); // retain the item ID while comparing the remapped value
                op(0x60,property("DataHandler"));
                op(0x5d,property("DataRef"));
                str("NSE:"+id);
                op(0x4a,property("DataRef"),1);
                str("m_dictItems");
                call("GetRemapIDString",2);
                jump(0x13,"stationary");
            }
            op(0x29); jump(0x10,"done");
            label("stationary"); op(0x29);
        }
        void stationaryStorageEquipped(boolean playState) {
            op(0xd0);
            if(playState) prop("sprPlayer");
            prop("m_dictSlots"); op(0x25,207);
            int publicNs=abc.constants.getMultiname(property("m_dictSlots")).namespace_index;
            int nsSet=abc.constants.getNamespaceSetId(new int[]{publicNs},true);
            op(0x66,abc.constants.getMultinameId(Multiname.createMultinameL(false,nsSet),true));
            op(0x2a); op(0x20); jump(0x14,"slotReady");
            op(0x29); jump(0x10,"done");
            label("slotReady"); call("SocketedItem",0);
            op(0x2a); op(0x20); jump(0x14,"itemReady");
            op(0x29); jump(0x10,"done");
            label("itemReady"); prop("IDString"); stationaryStorageId();
        }
    }

    static void patch(SWF swf,String className,String methodName,String kind) {
        ScriptPack p=swf.getAS3Packs().stream().filter(s->s.getClassPath().toString().equals(className)).findFirst().orElseThrow();
        ABC a=p.abc;
        TraitClass c=(TraitClass)a.script_info.get(p.scriptIndex).traits.traits.stream().filter(t->t instanceof TraitClass).findFirst().orElseThrow();
        TraitMethodGetterSetter trait=(TraitMethodGetterSetter)a.instance_info.get(c.class_info).instance_traits.traits.stream()
            .filter(t->t instanceof TraitMethodGetterSetter && a.constants.getString(a.constants.getMultiname(t.name_index).name_index).equals(methodName)).findFirst().orElseThrow();
        MethodBody body=a.bodies.stream().filter(b->b.method_info==trait.method_info).findFirst().orElseThrow();
        byte[] original=body.getCodeBytes().clone();
        if(body.exceptions.length!=0 || original[0]!=(byte)0xd0 || original[1]!=0x30) throw new IllegalStateException("Unexpected method prologue: "+methodName);
        int insertion=2;
        Code code=new Code(a);
        switch(kind) {
            case "accept" -> {
                code.op(0xd0); code.prop("nSlotIndex"); code.op(0x25,207); code.jump(0x14,"done");
                code.op(0xd1); code.op(0x20); code.jump(0x13,"done");
                code.op(0xd1); code.prop("IDString"); code.stationaryStorageId();
                code.op(0xd0); code.prop("m_sprOwner"); code.op(0xb2,code.property("Player")); code.jump(0x11,"done");
                code.op(0x27); code.op(0x48);
            }
            case "move" -> {
                code.op(0xd1); code.op(0xd0); code.prop("tilCurrentHex"); code.jump(0x13,"done");
                code.stationaryStorageEquipped(true);
                code.op(0xd0); code.prop("grpMsg"); code.str("Remove the stationary storage before moving.");
                code.op(0x4f,code.property("MessageFloaty"),1); code.op(0x47);
            }
            case "canMove" -> {
                code.stationaryStorageEquipped(false); code.op(0x27); code.op(0x48);
            }
            case "hud" -> {
                // Original method computes current/max moves into locals 1 and 2.
                var instructions=body.getCode().code;
                int at=-1;
                for(int i=0;i<instructions.size()-1;i++) {
                    var ins=instructions.get(i);
                    if(ins.getAddress()==76 && ins.definition.instructionName.equals("setlocal2")) {
                        at=(int)instructions.get(i+1).getAddress(); break;
                    }
                }
                if(at!=77)throw new IllegalStateException("Unexpected HUD layout");
                insertion=at;
                code.stationaryStorageEquipped(true);
                code.op(0x24,0); code.op(0x75); code.op(0xd5);
                code.op(0x24,0); code.op(0x75); code.op(0xd6);
            }
            default -> throw new IllegalArgumentException(kind);
        }
        code.label("done"); byte[] addition=code.bytes();
        // An insertion after the prologue must not split an existing branch span.
        for(var ins:body.getCode().code) {
            if(!ins.isBranch())continue;
            for(long dest:ins.getOffsets()) {
                if((ins.getAddress()<insertion && dest>insertion) || (ins.getAddress()>=insertion && dest<insertion))
                    throw new IllegalStateException("Existing branch crosses insertion: "+methodName+" "+ins.getAddress()+" -> "+dest);
            }
        }
        ByteArrayOutputStream result=new ByteArrayOutputStream();
        result.write(original,0,insertion); result.writeBytes(addition); result.write(original,insertion,original.length-insertion);
        body.setCodeBytes(result.toByteArray());body.max_stack=Math.max(body.max_stack,6);
        ((Tag)a.parentTag).setModified(true);
        System.out.println(className+"."+methodName+" original "+original.length+" bytes, inserted "+addition.length);
    }

    public static void main(String[] args) throws Exception {
        SWF swf=new SWF(Files.newInputStream(Path.of(args[0])),false);
        patch(swf,"GUIInventorySlot","AcceptsItem","accept");
        patch(swf,"PlayState","MovePlayer","move");
        patch(swf,"Creature","CanMove","canMove");
        patch(swf,"PlayState","UpdatePlayerUI","hud");
        try(var out=Files.newOutputStream(Path.of(args[1]))) {swf.saveTo(out);}
    }
}
