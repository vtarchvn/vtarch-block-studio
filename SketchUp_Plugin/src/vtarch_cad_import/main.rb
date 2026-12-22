require 'sketchup.rb'

module VTARCH
  module CadImport3D
    LAST_EXPORT_POINTER = File.join(ENV['APPDATA'].to_s, 'VTARCH', 'last_sketchup_export.txt')

    def self.run_script_file(rb_path)
      unless rb_path && File.exist?(rb_path)
        UI.messagebox("Khong tim thay file script:\n#{rb_path}")
        return
      end
      begin
        load rb_path
      rescue => e
        UI.messagebox("Loi khi chay VTARCH Auto-3D:\n#{e.message}")
      end
    end

    def self.import_latest_from_autocad
      unless File.exist?(LAST_EXPORT_POINTER)
        UI.messagebox("Chua co file nao duoc xuat tu AutoCAD (VTARCH Block Studio).\n\nHay bam 'Xuat 1 tang -> SketchUp' hoac 'Xep nhieu tang -> SU' ben AutoCAD truoc, hoac dung nut 'Chon file .rb / .dwg...'!")
        return
      end
      target = File.read(LAST_EXPORT_POINTER, encoding: 'UTF-8').strip
      if target.empty? || !File.exist?(target)
        UI.messagebox("Khong tim thay file vua xuat:\n#{target}\n\nHay xuat lai tu AutoCAD hoac chon file thu cong.")
        return
      end
      if target.downcase.end_with?('.rb')
        run_script_file(target)
      else
        import_dwg_clean(target)
      end
    end

    def self.import_dwg_clean(dwg_path)
      model = Sketchup.active_model
      model.start_operation('VTARCH Import Clean DWG', true)
      begin
        ok = model.import(dwg_path, { :show_summary => false, :merge_coplanar_faces => true, :preserve_origin => true })
        if ok
          model.active_view.zoom_extents
          UI.messagebox("Da nhap thanh cong file CAD sach:\n#{File.basename(dwg_path)}")
        else
          UI.messagebox("Khong nhap duoc file DWG:\n#{dwg_path}")
        end
      ensure
        model.commit_operation
      end
    end

    def self.pick_and_import
      path = UI.openpanel('VTARCH — Chon file .rb (Auto-3D) hoac .dwg sach', '', 'VTARCH SketchUp (*.rb;*.dwg)|*.rb;*.dwg||')
      return unless path && !path.empty?
      if path.downcase.end_with?('.rb')
        run_script_file(path)
      else
        import_dwg_clean(path)
      end
    end

    unless file_loaded?(__FILE__)
      menu = UI.menu('Extensions').add_submenu('VTARCH CAD -> 3D')
      cmd_latest = UI::Command.new('Nhap file vua xuat tu AutoCAD (1-Click 3D)') { import_latest_from_autocad }
      cmd_latest.tooltip = 'Tu dong nhap & dung 3D file vua xuat tu VTARCH Block Studio (AutoCAD)'
      cmd_latest.status_bar_text = 'VTARCH: Nhap 1-Click ban ve vua xuat tu AutoCAD va tu dung tuong/cot 3D'

      cmd_pick = UI::Command.new('Chon file .rb / .dwg thu cong...') { pick_and_import }
      cmd_pick.tooltip = 'Chon bat ky file .rb (Auto-3D) hoac .dwg sach de nhap vao SketchUp'
      cmd_pick.status_bar_text = 'VTARCH: Chon file .rb hoac .dwg de nhap vao SketchUp'

      menu.add_item(cmd_latest)
      menu.add_item(cmd_pick)

      tb = UI::Toolbar.new('VTARCH CAD -> 3D')
      tb.add_item(cmd_latest)
      tb.add_item(cmd_pick)
      tb.restore

      file_loaded(__FILE__)
    end
  end
end
