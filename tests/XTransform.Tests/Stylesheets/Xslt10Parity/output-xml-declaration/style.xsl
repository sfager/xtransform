<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="xml" encoding="UTF-8" standalone="yes" version="1.0"/>
<xsl:template match="/"><root a="1" b='two "quoted"'>text &amp; &lt; &gt; é € <e/><f></f></root></xsl:template>
</xsl:stylesheet>
