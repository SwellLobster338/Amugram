        ; Leaf function. Return the ARM32 stack pointer at the call site.
        AREA |.text|, CODE, READONLY
        THUMB
        EXPORT CaptureMiniDiagnosticSp
CaptureMiniDiagnosticSp PROC
        MOV r0, sp
        BX lr
        ENDP
        END
