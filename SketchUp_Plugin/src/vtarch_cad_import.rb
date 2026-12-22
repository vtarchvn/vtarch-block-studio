require 'sketchup.rb'
require 'extensions.rb'

module VTARCH
  module CadImport3D
    unless file_loaded?(__FILE__)
      ext = SketchupExtension.new('VTARCH CAD to 3D Importer', 'vtarch_cad_import/main')
      ext.description = 'Nhap 1-Click file CAD sach tu VTARCH Block Studio (AutoCAD) va tu dong dong mat + Push/Pull dung tuong 3D.'
      ext.version     = '1.0.0'
      ext.copyright   = 'VTARCH (vtarchvn)'
      ext.creator     = 'VTARCH'
      Sketchup.register_extension(ext, true)
      file_loaded(__FILE__)
    end
  end
end
