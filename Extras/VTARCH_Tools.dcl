vtarch_main : dialog {
  label = "VTARCH Tools - Quan ly & Chen Block (0 Layer Rac)";
  : row {
    : boxed_column {
      label = "Lenh ve nhanh";
      width = 24;
      : button { key = "btn_vecua";  label = "Ve Cua 3 diem (VE_CUA)"; }
      : button { key = "btn_latcua"; label = "Lat Huong Cua (LAT_CUA)"; }
      : button { key = "btn_vebep";  label = "Ve Bep Thang (VE_BEP)"; }
      : button { key = "btn_vebepl"; label = "Ve Bep Chu L (VE_BEP_L)"; }
      : spacer { height = 1; }
      : text { label = "Meo: Them VTARCH_Tools.lsp"; }
      : text { label = "vao APPLOAD -> Startup Suite"; }
    }
    : boxed_column {
      label = "Thu vien Block cua ban";
      width = 40;
      : list_box {
        key = "blk_list";
        height = 10;
        width = 38;
      }
      : row {
        : text { label = "Layer chen:"; width = 11; }
        : popup_list { key = "lyr_pop"; width = 25; }
      }
      : row {
        : button { key = "btn_insert";   label = "Chen Block"; is_default = true; }
        : button { key = "btn_add_pick"; label = "+ Chon tren CAD"; }
      }
      : row {
        : button { key = "btn_add_dwg";  label = "+ Tu file DWG..."; }
        : button { key = "btn_remove";   label = "Xoa khoi DS"; }
      }
    }
  }
  : row {
    : text { key = "lbl_status"; label = "Chon Block roi bam Chen Block hoac them Block moi."; width = 54; }
    : cancel_button { key = "cancel"; label = "Dong"; }
  }
}
